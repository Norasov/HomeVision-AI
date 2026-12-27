using HomeVision.Application.DTOs;
using HomeVision.Application.Responses;
using HomeVision.Domain.Entities;

namespace HomeVision.Application.Interfaces;

/// <summary>
/// Публикация и профиль автора, которого может не быть. Поле не называется Author:
/// иначе AutoMapper принял бы Author.Id за AuthorId.
/// </summary>
public record ListingWithAuthor(Listing Listing, AuthorProfile? Profile);

/// <summary>Публикации маркетплейса. Снятые с публикации не возвращает ни один метод.</summary>
public interface IListingRepository
{
    void Add(Listing listing);

    /// <summary>Публикация с метками для изменения.</summary>
    Task<Listing?> FindAsync(Guid id, CancellationToken cancellationToken);

    Task<ListingWithAuthor?> FindWithAuthorAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Страница открытых публикаций, новые сверху.</summary>
    Task<PagedResponse<List<ListingListItemDto>>> GetPageAsync(ListingQuery query, CancellationToken cancellationToken);

    /// <summary>Метки открытых публикаций по алфавиту.</summary>
    Task<List<string>> GetTagNamesAsync(CancellationToken cancellationToken);

    /// <summary>Уже существующие метки с такими именами.</summary>
    Task<List<Tag>> FindTagsAsync(List<string> names, CancellationToken cancellationToken);

    /// <summary>Возвращает false, если публикацию или метку успел изменить другой запрос.</summary>
    Task<bool> TrySaveAsync(CancellationToken cancellationToken);
}
