using HomeVision.Domain.Entities;

namespace HomeVision.Application.Interfaces;

public interface IRoomTypeRepository
{
    Task<List<RoomType>> GetAllAsync(CancellationToken cancellationToken);
}
