using HomeVision.Application.Interfaces;
using HomeVision.Domain.Entities;
using HomeVision.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace HomeVision.Infrastructure.Repositories;

public class GenerationRunRepository(AppDbContext context) : IGenerationRunRepository
{
    public async Task AddAsync(GenerationRun run, CancellationToken cancellationToken)
    {
        context.GenerationRuns.Add(run);
        await context.SaveChangesAsync(cancellationToken);
    }

    public Task<GenerationRun?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        context.GenerationRuns.AsNoTracking().FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

    public Task<int> DeleteUnusedAsync(DateTime createdBefore, CancellationToken cancellationToken) =>
        context.GenerationRuns
            .Where(r => r.CreatedAt < createdBefore && !context.ProjectVersions.Any(v => v.RunId == r.Id))
            .ExecuteDeleteAsync(cancellationToken);
}
