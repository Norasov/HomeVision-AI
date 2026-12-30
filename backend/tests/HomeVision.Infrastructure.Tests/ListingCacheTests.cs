using HomeVision.Application.DTOs;
using HomeVision.Application.Responses;
using HomeVision.Domain.Entities;
using HomeVision.Infrastructure.Caching;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;

namespace HomeVision.Infrastructure.Tests;

public class ListingCacheTests
{
    private readonly MemoryDistributedCache _store = new(Options.Create(new MemoryDistributedCacheOptions()));
    private readonly Mock<ILogger<ListingCache>> _logger = new();
    private int _loads;

    // К-01
    [Fact]
    public async Task GetListing_SecondRead_ComesFromCacheUnchanged()
    {
        // Arrange
        var cache = CreateCache(_store);
        var id = Guid.NewGuid();
        await cache.GetListingAsync(id, () => LoadListingAsync(id, "Дом"), CancellationToken.None);

        // Act
        var listing = await cache.GetListingAsync(id, () => LoadListingAsync(id, "Другой"), CancellationToken.None);

        // Assert
        Assert.Equal(1, _loads);
        Assert.Equal((id, "Дом", ListingStatus.Hidden, 12.5m), (listing!.Id, listing.Title, listing.Status, listing.Price));
        Assert.Equal(7, Assert.Single(listing.Plan.Floors).Number);
        Assert.NotNull(await _store.GetStringAsync($"listing:v2:{id}"));
    }

    // После обновления сервера в Redis ещё лежат ответы без оформления
    [Fact]
    public async Task GetListing_EntryOfPreviousVersion_IsNotUsed()
    {
        // Arrange
        var id = Guid.NewGuid();
        await _store.SetStringAsync($"listing:{id}", "{\"Title\":\"Старая запись\"}");

        // Act
        var listing = await CreateCache(_store).GetListingAsync(id, () => LoadListingAsync(id, "Дом"), CancellationToken.None);

        // Assert
        Assert.Equal((1, "Дом"), (_loads, listing!.Title));
    }

    // Публикация, которой нет, не должна запомниться: её могут создать или вернуть
    [Fact]
    public async Task GetListing_Missing_IsNotCached()
    {
        // Arrange
        var cache = CreateCache(_store);
        var id = Guid.NewGuid();
        await cache.GetListingAsync(id, () => Task.FromResult<ListingDto?>(null), CancellationToken.None);

        // Act
        var listing = await cache.GetListingAsync(id, () => LoadListingAsync(id, "Дом"), CancellationToken.None);

        // Assert
        Assert.NotNull(listing);
    }

    // К-02, К-03
    [Fact]
    public async Task Invalidate_ChangedListing_ReloadsListingPagesAndTags()
    {
        // Arrange
        var cache = CreateCache(_store);
        var (changed, other) = (Guid.NewGuid(), Guid.NewGuid());
        var query = new ListingQuery { Tag = "дача" };
        await ReadAllAsync();

        // Act
        await cache.InvalidateAsync(changed);
        _loads = 0;
        await ReadAllAsync();

        // Assert: заново прочитаны публикация, страница и метки, но не чужая публикация
        Assert.Equal(3, _loads);

        async Task ReadAllAsync()
        {
            await cache.GetListingAsync(changed, () => LoadListingAsync(changed, "Дом"), CancellationToken.None);
            await cache.GetListingAsync(other, () => LoadListingAsync(other, "Дом"), CancellationToken.None);
            await cache.GetPageAsync(query, () => LoadPageAsync(1), CancellationToken.None);
            await cache.GetTagsAsync(LoadTagsAsync, CancellationToken.None);
        }
    }

    [Fact]
    public async Task GetPage_DifferentFilters_AreCachedSeparately()
    {
        // Arrange
        var cache = CreateCache(_store);
        await cache.GetPageAsync(new ListingQuery { PageNumber = 1 }, () => LoadPageAsync(1), CancellationToken.None);

        // Act
        var second = await cache.GetPageAsync(new ListingQuery { PageNumber = 2 }, () => LoadPageAsync(2), CancellationToken.None);
        var repeated = await cache.GetPageAsync(new ListingQuery { PageNumber = 2 }, () => LoadPageAsync(3), CancellationToken.None);

        // Assert
        Assert.Equal(2, second.PageNumber);
        Assert.Equal((2, 41, 5, "Дом", true, 200),
            (repeated.PageNumber, repeated.TotalRecords, repeated.TotalPages, Assert.Single(repeated.Data!).Title, repeated.Success, repeated.Code));
    }

    // К-05
    [Fact]
    public async Task AnyMethod_RedisIsDown_ReadsDatabaseAndLogsWarning()
    {
        // Arrange
        var redis = new Mock<IDistributedCache>();
        redis.SetReturnsDefault(Task.FromException<byte[]?>(new TimeoutException("Redis")));
        redis.SetReturnsDefault(Task.FromException(new TimeoutException("Redis")));
        var cache = CreateCache(redis.Object);
        var id = Guid.NewGuid();

        // Act
        var listing = await cache.GetListingAsync(id, () => LoadListingAsync(id, "Дом"), CancellationToken.None);
        var page = await cache.GetPageAsync(new ListingQuery(), () => LoadPageAsync(1), CancellationToken.None);
        var tags = await cache.GetTagsAsync(LoadTagsAsync, CancellationToken.None);
        await cache.InvalidateAsync(id);

        // Assert
        Assert.Equal((id, 1, "дача"), (listing!.Id, page.PageNumber, Assert.Single(tags)));
        _logger.Verify(l => l.Log(LogLevel.Warning, It.IsAny<EventId>(), It.IsAny<It.IsAnyType>(), It.IsAny<Exception?>(),
            It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Exactly(4));    // по одной записи на обращение
    }

    // Ошибка базы — не повод читать её ещё раз и писать про Redis
    [Fact]
    public async Task GetListing_DatabaseFails_ThrowsOnce()
    {
        // Arrange
        var cache = CreateCache(_store);

        // Act
        var exception = await Record.ExceptionAsync(() => cache.GetListingAsync(Guid.NewGuid(), () =>
        {
            _loads++;
            throw new InvalidOperationException("База недоступна");
        }, CancellationToken.None));

        // Assert
        Assert.IsType<InvalidOperationException>(exception);
        Assert.Equal(1, _loads);
        Assert.Empty(_logger.Invocations);
    }

    private ListingCache CreateCache(IDistributedCache store) => new(store, _logger.Object);

    private Task<ListingDto?> LoadListingAsync(Guid id, string title)
    {
        _loads++;
        return Task.FromResult<ListingDto?>(new ListingDto
        {
            Id = id,
            Title = title,
            Status = ListingStatus.Hidden,
            Price = 12.5m,
            Plan = new PlanDto { Floors = [new FloorDto { Number = 7 }] }
        });
    }

    private Task<PagedResponse<List<ListingListItemDto>>> LoadPageAsync(int number)
    {
        _loads++;
        return Task.FromResult(new PagedResponse<List<ListingListItemDto>>
        {
            Success = true,
            Code = 200,
            Data = [new ListingListItemDto { Title = "Дом" }],
            PageNumber = number,
            PageSize = 10,
            TotalRecords = 41
        });
    }

    private Task<List<string>> LoadTagsAsync()
    {
        _loads++;
        return Task.FromResult<List<string>>(["дача"]);
    }
}
