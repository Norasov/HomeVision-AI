using HomeVision.Application.DTOs;
using HomeVision.Application.Interfaces;
using HomeVision.Application.Responses;
using HomeVision.Domain.Entities;
using HomeVision.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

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

    public Task<PagedResponse<List<ProjectListItemDto>>> GetPageAsync(
        string ownerId, ProjectQuery query, CancellationToken cancellationToken)
    {
        var projects = context.Projects.Where(p => p.OwnerId == ownerId);
        if (query.Title is not null)
            projects = projects.Where(p => p.Title.ToLower().Contains(query.Title.ToLower()));
        if (query.Mode is not null)
            projects = projects.Where(p => p.Mode == query.Mode);

        // План версии в запрос не попадает, только короткое оформление
        var items =
            from p in projects
            let appearance = p.Versions.Where(v => v.Number == p.CurrentVersionNumber).Select(v => v.Appearance).FirstOrDefault()
            select new ProjectListItemDto
            {
                Id = p.Id,
                Title = p.Title,
                Mode = p.Mode,
                CurrentVersionNumber = p.CurrentVersionNumber,
                Revision = p.Revision,
                CreatedAt = p.CreatedAt,
                UpdatedAt = p.UpdatedAt,
                StyleId = QueryExtensions.GetStyleId(appearance),
                VariantId = QueryExtensions.GetVariantId(appearance)
            };
        return items
            .OrderByDescending(p => p.UpdatedAt)
            .ThenBy(p => p.Id)
            .ToPagedResponseAsync(query, cancellationToken);
    }

    public Task<PagedResponse<List<ProjectVersionListItemDto>>> GetVersionsAsync(
        Guid projectId, PageQuery page, CancellationToken cancellationToken) =>
        context.ProjectVersions
            .Where(v => v.ProjectId == projectId)
            .Select(v => new ProjectVersionListItemDto
            {
                Number = v.Number,
                CreatedAt = v.CreatedAt,
                StyleId = QueryExtensions.GetStyleId(v.Appearance),
                VariantId = QueryExtensions.GetVariantId(v.Appearance)
            })
            .OrderByDescending(v => v.Number)
            .ToPagedResponseAsync(page, cancellationToken);

    public Task<int> DeleteDraftsAsync(DateTime updatedBefore, CancellationToken cancellationToken) =>
        context.Projects
            .Where(p => p.OwnerId == null && p.UpdatedAt < updatedBefore)
            .ExecuteDeleteAsync(cancellationToken);

    public Task<bool> TrySaveAsync(CancellationToken cancellationToken) => context.TrySaveAsync(cancellationToken);
}
