using HomeVision.Application.DTOs;
using HomeVision.Application.Interfaces;
using HomeVision.Domain.Entities;
using HomeVision.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace HomeVision.Infrastructure.Repositories;

public class ProjectRepository(AppDbContext context) : IProjectRepository
{
    public void Add(Project project) => context.Projects.Add(project);

    public void Remove(Project project) => context.Projects.Remove(project);

    public Task<Project?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        context.Projects.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

    public Task<ProjectVersion?> FindVersionAsync(Guid projectId, int number, CancellationToken cancellationToken) =>
        context.ProjectVersions
            .AsNoTracking()
            .FirstOrDefaultAsync(v => v.ProjectId == projectId && v.Number == number, cancellationToken);

    public Task<List<ProjectVersionListItemDto>> GetVersionsAsync(Guid projectId, CancellationToken cancellationToken) =>
        context.ProjectVersions
            .Where(v => v.ProjectId == projectId)
            .OrderByDescending(v => v.Number)
            .Select(v => new ProjectVersionListItemDto { Number = v.Number, CreatedAt = v.CreatedAt })
            .ToListAsync(cancellationToken);

    public async Task<bool> TrySaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
        // Две одновременные версии получают один номер, и вторую может раньше остановить уникальный индекс
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return false;
        }
    }
}
