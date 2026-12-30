using AutoMapper;
using HomeVision.Application.DTOs;
using HomeVision.Application.Interfaces;
using HomeVision.Application.Responses;
using HomeVision.Domain.Entities;
using HomeVision.Domain.Planning;
using Microsoft.Extensions.Logging;

namespace HomeVision.Application.Services;

public interface IListingService
{
    /// <summary>Публикует версию своего проекта бесплатно.</summary>
    Task<GenericResponse<ListingDto>> PublishAsync(string userId, CreateListingDto dto, CancellationToken cancellationToken);

    Task<GenericResponse<ListingDto>> UpdateAsync(Guid id, string userId, UpdateListingDto dto, CancellationToken cancellationToken);

    Task<GenericResponse<ListingDto>> SetPriceAsync(Guid id, string userId, SetPriceDto dto, CancellationToken cancellationToken);

    /// <summary>Снимает с публикации навсегда. Скопированные проекты остаются.</summary>
    Task<GenericResponse<Guid>> RemoveAsync(Guid id, string userId, CancellationToken cancellationToken);

    /// <summary>Скрывает или возвращает любую публикацию. Роль проверяет контроллер.</summary>
    Task<GenericResponse<ListingDto>> SetVisibilityAsync(Guid id, bool isVisible, CancellationToken cancellationToken);
}

/// <summary>Изменение публикаций. Автора проверяет сервис (Б-13), после каждой записи сбрасывается кэш (К-02).</summary>
public class ListingService(
    IListingRepository listings, IProjectRepository projects, IListingCache cache, IMapper mapper,
    ILogger<ListingService> logger) : IListingService
{
    private const int MaxTagLength = 30;

    public async Task<GenericResponse<ListingDto>> PublishAsync(
        string userId, CreateListingDto dto, CancellationToken cancellationToken)
    {
        var project = await projects.FindAsync(dto.ProjectId!.Value, cancellationToken);
        if (project is null || project.OwnerId != userId)
            return Fail(404, "Проект не найден.");

        var version = await projects.FindVersionAsync(project.Id, dto.VersionNumber!.Value, cancellationToken);
        if (version is null)
            return Fail(404, "Версия не найдена.");

        // Скопированный план остаётся чужой работой и в другом оформлении
        if (version.IsDerivedFromListing)
            return Fail(400, "Это копия чужого проекта. Опубликовать можно только свою версию.");

        // Публикация хранит свою копию плана и оформления и не зависит от проекта
        var summary = PlanSummary.Create(version.Plan);
        var listing = new Listing
        {
            AuthorId = userId,
            ProjectVersionId = version.Id,
            Status = ListingStatus.Published,
            Plan = version.Plan,
            Appearance = version.Appearance,
            Mode = version.Plan.Mode,
            TotalAreaM2 = Math.Round(summary.TotalAreaMm2 / 1_000_000m, 2),
            WidthMm = summary.WidthMm,
            LengthMm = summary.LengthMm,
            Floors = summary.Floors,
            Bedrooms = summary.Bedrooms,
            HasGarage = summary.HasGarage,
            HasPool = summary.HasPool,
            CreatedAt = DateTime.UtcNow
        };
        if (!await TrySetTextsAsync(listing, dto, cancellationToken))
            return WrongTags();

        listings.Add(listing);
        return await SaveAsync(listing, code: 201, cancellationToken);
    }

    public async Task<GenericResponse<ListingDto>> UpdateAsync(
        Guid id, string userId, UpdateListingDto dto, CancellationToken cancellationToken)
    {
        if (await FindOwnAsync(id, userId, cancellationToken) is not { } listing)
            return NotFound();

        return await TrySetTextsAsync(listing, dto, cancellationToken)
            ? await SaveAsync(listing, code: 200, cancellationToken)
            : WrongTags();
    }

    public async Task<GenericResponse<ListingDto>> SetPriceAsync(
        Guid id, string userId, SetPriceDto dto, CancellationToken cancellationToken)
    {
        var price = dto.Price!.Value;
        if (decimal.Round(price, 2) != price)
            return Fail(400, "Поле price: не больше двух знаков после запятой.");
        if (await FindOwnAsync(id, userId, cancellationToken) is not { } listing)
            return NotFound();

        listing.Price = price;
        listing.Currency = dto.Currency!;
        return await SaveAsync(listing, code: 200, cancellationToken);
    }

    public async Task<GenericResponse<Guid>> RemoveAsync(Guid id, string userId, CancellationToken cancellationToken)
    {
        if (await FindOwnAsync(id, userId, cancellationToken) is not { } listing)
            return GenericResponse<Guid>.Fail(404, NotFoundMessage);

        // Строка остаётся в базе: на неё ссылаются копии (раздел 4.2 ТЗ)
        listing.Status = ListingStatus.Removed;
        if (!await listings.TrySaveAsync(cancellationToken))
            return GenericResponse<Guid>.Fail(409, OutdatedMessage);

        await cache.InvalidateAsync(id);
        logger.LogInformation("Listing {ListingId} removed", id);
        return GenericResponse<Guid>.Ok(id);
    }

    public async Task<GenericResponse<ListingDto>> SetVisibilityAsync(Guid id, bool isVisible, CancellationToken cancellationToken)
    {
        if (await listings.FindAsync(id, cancellationToken) is not { } listing)
            return NotFound();

        listing.Status = isVisible ? ListingStatus.Published : ListingStatus.Hidden;
        return await SaveAsync(listing, code: 200, cancellationToken);
    }

    private async Task<Listing?> FindOwnAsync(Guid id, string userId, CancellationToken cancellationToken)
    {
        var listing = await listings.FindAsync(id, cancellationToken);
        if (listing is null || listing.AuthorId == userId)
            return listing;

        logger.LogWarning("Access to listing {ListingId} denied", id);
        return null;
    }

    /// <summary>Возвращает false, если метки неверны. Тогда публикация не меняется.</summary>
    private async Task<bool> TrySetTextsAsync(Listing listing, UpdateListingDto dto, CancellationToken cancellationToken)
    {
        var names = (dto.Tags ?? []).Select(t => t?.Trim().ToLowerInvariant() ?? "").Distinct().ToList();
        if (names.Exists(n => n.Length is 0 or > MaxTagLength))
            return false;

        var existing = await listings.FindTagsAsync(names, cancellationToken);
        listing.Tags = [.. existing, .. names.Except(existing.Select(t => t.Name)).Select(n => new Tag { Name = n })];
        listing.Title = dto.Title!.Trim();
        listing.Description = dto.Description?.Trim() ?? "";
        listing.Terms = dto.Terms?.Trim() ?? "";
        return true;
    }

    private async Task<GenericResponse<ListingDto>> SaveAsync(Listing listing, int code, CancellationToken cancellationToken)
    {
        if (!await listings.TrySaveAsync(cancellationToken))
            return Fail(409, OutdatedMessage);

        await cache.InvalidateAsync(listing.Id);
        logger.LogInformation("Listing {ListingId} saved with status {Status}", listing.Id, listing.Status);
        return await listings.FindWithAuthorAsync(listing.Id, cancellationToken) is { } saved
            ? GenericResponse<ListingDto>.Ok(mapper.Map<ListingDto>(saved), code: code)
            : NotFound();
    }

    private const string NotFoundMessage = "Публикация не найдена.";
    private const string OutdatedMessage = "Публикацию уже изменил другой запрос. Повторите действие.";

    private static GenericResponse<ListingDto> NotFound() => Fail(404, NotFoundMessage);

    private static GenericResponse<ListingDto> WrongTags() => Fail(400, $"Поле tags: длина метки от 1 до {MaxTagLength} символов.");

    private static GenericResponse<ListingDto> Fail(int code, string error) => GenericResponse<ListingDto>.Fail(code, error);
}
