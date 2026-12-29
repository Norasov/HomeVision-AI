using HomeVision.Application.DTOs;
using HomeVision.Application.Responses;
using HomeVision.Domain.Entities;

namespace HomeVision.Application.Interfaces;

public interface IProjectRepository
{
    void Add(Project project);

    void Remove(Project project);

    /// <summary>Проект для изменения, без версий.</summary>
    Task<Project?> FindAsync(Guid id, CancellationToken cancellationToken);

    Task<ProjectVersion?> FindVersionAsync(Guid projectId, int number, CancellationToken cancellationToken);

    Task<PagedResponse<List<ProjectListItemDto>>> GetPageAsync(string ownerId, ProjectQuery query, CancellationToken cancellationToken);

    Task<PagedResponse<List<ProjectVersionListItemDto>>> GetVersionsAsync(Guid projectId, PageQuery page, CancellationToken cancellationToken);

    /// <summary>Удаляет черновики гостей, которые не меняли с указанного времени. Возвращает их число.</summary>
    Task<int> DeleteDraftsAsync(DateTime updatedBefore, CancellationToken cancellationToken);

    /// <summary>Возвращает false, если проект успел изменить кто-то другой (Б-18).</summary>
    Task<bool> TrySaveAsync(CancellationToken cancellationToken);
}
