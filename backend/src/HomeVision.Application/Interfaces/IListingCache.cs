using HomeVision.Application.DTOs;
using HomeVision.Application.Responses;

namespace HomeVision.Application.Interfaces;

/// <summary>
/// Общий кэш маркетплейса (раздел 9.1 ТЗ). Методы Get сначала смотрят в кэш, а при промахе вызывают load и запоминают ответ.
/// Если кэш недоступен, данные каждый раз читает load (К-05).
/// </summary>
public interface IListingCache
{
    Task<ListingDto?> GetListingAsync(Guid id, Func<Task<ListingDto?>> load, CancellationToken cancellationToken);

    Task<PagedResponse<List<ListingListItemDto>>> GetPageAsync(
        ListingQuery query, Func<Task<PagedResponse<List<ListingListItemDto>>>> load, CancellationToken cancellationToken);

    Task<List<string>> GetTagsAsync(Func<Task<List<string>>> load, CancellationToken cancellationToken);

    /// <summary>
    /// Вызывается после сохранения: убирает изменённые публикации, метки и все страницы поиска (К-02, К-03).
    /// Отменить нельзя: данные в базе уже новые.
    /// </summary>
    Task InvalidateAsync(params IReadOnlyCollection<Guid> listingIds);
}
