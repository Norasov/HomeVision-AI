using System.Security.Cryptography;
using System.Text.Json;
using HomeVision.Application.DTOs;
using HomeVision.Application.Interfaces;
using HomeVision.Application.Responses;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;

namespace HomeVision.Infrastructure.Caching;

/// <summary>Кэш маркетплейса в Redis. Любой его сбой — это Warning и чтение из базы (К-05).</summary>
public class ListingCache(IDistributedCache cache, ILogger<ListingCache> logger) : IListingCache
{
    private const string TagsKey = "tags:all";
    private const string StampKey = "listings:stamp";

    // v2: в ответах появилось оформление. Записи прежней версии не читаются и доживают свои 30 минут.
    // При изменении ListingDto или ListingListItemDto увеличить номер
    private const string Version = "v2";

    private static readonly DistributedCacheEntryOptions TagsTime = CreateOptions(absoluteMinutes: 30);
    private static readonly DistributedCacheEntryOptions ListingTime = CreateOptions(absoluteMinutes: 30, slidingMinutes: 2);
    private static readonly DistributedCacheEntryOptions PageTime = CreateOptions(absoluteMinutes: 10, slidingMinutes: 2);

    // shortcut: копия может остаться старой до 30 минут, если публикацию изменили, пока другой запрос её читал,
    // или если Redis не ответил именно на удаление ключа. Когда это станет заметно, добавить метку stamp и в этот ключ
    public Task<ListingDto?> GetListingAsync(Guid id, Func<Task<ListingDto?>> load, CancellationToken cancellationToken) =>
        GetOrLoadAsync(GetListingKey(id), ListingTime, load, cancellationToken);

    public Task<List<string>> GetTagsAsync(Func<Task<List<string>>> load, CancellationToken cancellationToken) =>
        GetOrLoadAsync(TagsKey, TagsTime, load, cancellationToken);

    public async Task<PagedResponse<List<ListingListItemDto>>> GetPageAsync(
        ListingQuery query, Func<Task<PagedResponse<List<ListingListItemDto>>>> load, CancellationToken cancellationToken)
    {
        string? stamp;
        try
        {
            stamp = await cache.GetStringAsync(StampKey, cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            LogUnavailable(ex);
            return await load();
        }

        // Метка прочитана раньше базы, поэтому устаревший ответ попадёт под старую метку и больше не прочитается
        var hash = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(query)));
        return await GetOrLoadAsync($"listings:{Version}:{stamp ?? "0"}:{hash}", PageTime, load, cancellationToken);
    }

    public async Task InvalidateAsync(params IReadOnlyCollection<Guid> listingIds)
    {
        try
        {
            foreach (var id in listingIds)
                await cache.RemoveAsync(GetListingKey(id));
            await cache.RemoveAsync(TagsKey);
            await cache.SetStringAsync(StampKey, Guid.NewGuid().ToString("N"), new DistributedCacheEntryOptions());
        }
        catch (Exception ex)
        {
            LogUnavailable(ex);
        }
    }

    private async Task<T> GetOrLoadAsync<T>(
        string key, DistributedCacheEntryOptions options, Func<Task<T>> load, CancellationToken cancellationToken)
    {
        try
        {
            if (await cache.GetStringAsync(key, cancellationToken) is { } json)
                return JsonSerializer.Deserialize<T>(json)!;
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            LogUnavailable(ex);
            return await load();
        }

        var value = await load();
        if (value is null)
            return value;

        try
        {
            await cache.SetStringAsync(key, JsonSerializer.Serialize(value), options, cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            LogUnavailable(ex);
        }

        return value;
    }

    private static string GetListingKey(Guid id) => $"listing:{Version}:{id}";

    private static DistributedCacheEntryOptions CreateOptions(int absoluteMinutes, int? slidingMinutes = null) => new()
    {
        AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(absoluteMinutes),
        SlidingExpiration = slidingMinutes is null ? null : TimeSpan.FromMinutes(slidingMinutes.Value)
    };

    private void LogUnavailable(Exception exception) =>
        logger.LogWarning("Marketplace cache is unavailable, the database is used: {ErrorType}", exception.GetType().Name);
}
