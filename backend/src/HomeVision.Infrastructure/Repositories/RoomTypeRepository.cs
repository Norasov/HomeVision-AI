using HomeVision.Application.Interfaces;
using HomeVision.Domain.Entities;
using HomeVision.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace HomeVision.Infrastructure.Repositories;

public class RoomTypeRepository(AppDbContext context) : IRoomTypeRepository
{
    public Task<List<RoomType>> GetAllAsync(CancellationToken cancellationToken) => context.RoomTypes
        .AsNoTracking()
        .OrderBy(t => t.Name)
        .ThenBy(t => t.Id)
        .ToListAsync(cancellationToken);
}
