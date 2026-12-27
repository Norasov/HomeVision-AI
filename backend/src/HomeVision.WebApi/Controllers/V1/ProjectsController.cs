using Asp.Versioning;
using HomeVision.Application.DTOs;
using HomeVision.Application.Responses;
using HomeVision.Application.Services;
using Microsoft.AspNetCore.Mvc;

namespace HomeVision.WebApi.Controllers.V1;

/// <summary>Проекты гостя. Ключ черновика передаётся в заголовке и никогда не стоит в адресе (Б-16).</summary>
[ApiVersion("1.0")]
public class ProjectsController(IProjectService projectService) : ApiControllerBase
{
    private const string DraftKeyHeader = "X-Draft-Key";

    /// <summary>Сохраняет вариант запуска. Ключ черновика возвращается только в этом ответе.</summary>
    [HttpPost]
    public async Task<ActionResult<GenericResponse<CreatedProjectDto>>> Create(
        CreateProjectDto dto, CancellationToken cancellationToken) =>
        ToResponse(await projectService.CreateAsync(dto, cancellationToken));

    /// <summary>Проект с текущим планом.</summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<GenericResponse<ProjectDto>>> GetById(
        Guid id, [FromHeader(Name = DraftKeyHeader)] string? draftKey, CancellationToken cancellationToken) =>
        ToResponse(await projectService.GetAsync(id, draftKey, cancellationToken));

    /// <summary>Переименовывает проект.</summary>
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<GenericResponse<ProjectDto>>> Update(
        Guid id, [FromHeader(Name = DraftKeyHeader)] string? draftKey, UpdateProjectDto dto, CancellationToken cancellationToken) =>
        ToResponse(await projectService.UpdateAsync(id, draftKey, dto, cancellationToken));

    /// <summary>Удаляет проект и все его версии.</summary>
    [HttpDelete("{id:guid}")]
    public async Task<ActionResult<GenericResponse<Guid>>> Delete(
        Guid id, [FromHeader(Name = DraftKeyHeader)] string? draftKey, CancellationToken cancellationToken) =>
        ToResponse(await projectService.DeleteAsync(id, draftKey, cancellationToken));

    /// <summary>Список версий без планов, новые сверху.</summary>
    [HttpGet("{id:guid}/versions")]
    public async Task<ActionResult<GenericResponse<List<ProjectVersionListItemDto>>>> GetVersions(
        Guid id, [FromHeader(Name = DraftKeyHeader)] string? draftKey, CancellationToken cancellationToken) =>
        ToResponse(await projectService.GetVersionsAsync(id, draftKey, cancellationToken));

    /// <summary>Одна версия с планом.</summary>
    [HttpGet("{id:guid}/versions/{number:int}")]
    public async Task<ActionResult<GenericResponse<ProjectVersionDto>>> GetVersion(
        Guid id, int number, [FromHeader(Name = DraftKeyHeader)] string? draftKey, CancellationToken cancellationToken) =>
        ToResponse(await projectService.GetVersionAsync(id, number, draftKey, cancellationToken));

    /// <summary>Сохраняет ещё один вариант как новую версию.</summary>
    [HttpPost("{id:guid}/versions")]
    public async Task<ActionResult<GenericResponse<ProjectDto>>> AddVersion(
        Guid id, [FromHeader(Name = DraftKeyHeader)] string? draftKey, AddProjectVersionDto dto, CancellationToken cancellationToken) =>
        ToResponse(await projectService.AddVersionAsync(id, draftKey, dto, cancellationToken));
}
