using HomeVision.Application.Interfaces;
using HomeVision.Domain.Entities;
using HomeVision.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace HomeVision.Infrastructure.Repositories;

/// <summary>Справочник читают при каждом запуске генератора, а меняют редко, поэтому он лежит в кэше (К-01).</summary>
public class RoomTypeRepository(AppDbContext context, IMemoryCache cache) : IRoomTypeRepository
{
    private const string CacheKey = "room-types:all";
    private static readonly TimeSpan CacheTime = TimeSpan.FromMinutes(30);

    public async Task<List<RoomType>> GetAllAsync(CancellationToken cancellationToken) =>
        (await cache.GetOrCreateAsync(CacheKey, entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = CacheTime;
            return context.RoomTypes
                .AsNoTracking()
                .OrderBy(t => t.Name)
                .ThenBy(t => t.Id)
                .ToListAsync(cancellationToken);
        }))!;

    public Task<RoomType?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        context.RoomTypes.FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

    public async Task SaveAsync(CancellationToken cancellationToken)
    {
        await context.SaveChangesAsync(cancellationToken);
        cache.Remove(CacheKey);    // К-02
    }
}
