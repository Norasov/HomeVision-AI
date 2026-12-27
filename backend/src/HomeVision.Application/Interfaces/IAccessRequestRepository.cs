using HomeVision.Application.DTOs;
using HomeVision.Application.Responses;
using HomeVision.Domain.Entities;

namespace HomeVision.Application.Interfaces;

public interface IAccessRequestRepository
{
    void Add(AccessRequest request);

    /// <summary>Заявка для изменения.</summary>
    Task<AccessRequest?> FindAsync(Guid listingId, string buyerId, CancellationToken cancellationToken);

    /// <summary>Заявка вместе с названием публикации и именем покупателя.</summary>
    Task<AccessRequestDto> GetAsync(Guid listingId, string buyerId, CancellationToken cancellationToken);

    /// <summary>Заявки на публикации автора, новые сверху.</summary>
    Task<PagedResponse<List<AccessRequestDto>>> GetIncomingAsync(string authorId, PageQuery page, CancellationToken cancellationToken);

    /// <summary>Заявки самого покупателя, новые сверху.</summary>
    Task<PagedResponse<List<AccessRequestDto>>> GetOutgoingAsync(string buyerId, PageQuery page, CancellationToken cancellationToken);

    /// <summary>Возвращает false, если такая заявка уже есть.</summary>
    Task<bool> TrySaveAsync(CancellationToken cancellationToken);
}
