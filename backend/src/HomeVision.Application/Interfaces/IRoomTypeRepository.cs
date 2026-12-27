using HomeVision.Domain.Entities;

namespace HomeVision.Application.Interfaces;

public interface IRoomTypeRepository
{
    Task<List<RoomType>> GetAllAsync(CancellationToken cancellationToken);

    /// <summary>Тип для изменения, всегда из базы.</summary>
    Task<RoomType?> FindAsync(Guid id, CancellationToken cancellationToken);

    Task SaveAsync(CancellationToken cancellationToken);
}
