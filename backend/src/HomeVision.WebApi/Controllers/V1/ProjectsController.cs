using Asp.Versioning;
using HomeVision.Application.DTOs;
using HomeVision.Application.Responses;
using HomeVision.Application.Services;
using HomeVision.WebApi.Extensions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace HomeVision.WebApi.Controllers.V1;

/// <summary>Проекты пользователя и гостя. Ключ черновика передаётся в заголовке и никогда не стоит в адресе (Б-16).</summary>
[ApiVersion("1.0")]
public class ProjectsController(IProjectService projectService) : ApiControllerBase
{
    private const string DraftKeyHeader = "X-Draft-Key";

    /// <summary>Сохраняет вариант запуска. Гость получает ключ черновика, и только в этом ответе.</summary>
    [HttpPost]
    [EnableRateLimiting(WebApiRegistration.SavePolicy)]
    public async Task<ActionResult<GenericResponse<CreatedProjectDto>>> Create(
        CreateProjectDto dto, CancellationToken cancellationToken) =>
        ToResponse(await projectService.CreateAsync(dto, UserId, cancellationToken));

    /// <summary>Мои проекты: фильтр по названию и режиму, недавно изменённые сверху.</summary>
    [HttpGet]
    [Authorize]
    [ProducesResponseType<PagedResponse<List<ProjectListItemDto>>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<GenericResponse<List<ProjectListItemDto>>>> GetMine(
        [FromQuery] ProjectQuery query, CancellationToken cancellationToken) =>
        ToResponse(await projectService.GetMineAsync(UserId!, query, cancellationToken));

    /// <summary>Проект с текущим планом.</summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<GenericResponse<ProjectDto>>> GetById(
        Guid id, [FromHeader(Name = DraftKeyHeader)] string? draftKey, CancellationToken cancellationToken) =>
        ToResponse(await projectService.GetAsync(id, GetAccess(draftKey), cancellationToken));

    /// <summary>Переименовывает проект.</summary>
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<GenericResponse<ProjectDto>>> Update(
        Guid id, [FromHeader(Name = DraftKeyHeader)] string? draftKey, UpdateProjectDto dto, CancellationToken cancellationToken) =>
        ToResponse(await projectService.UpdateAsync(id, GetAccess(draftKey), dto, cancellationToken));

    /// <summary>Удаляет проект и все его версии.</summary>
    [HttpDelete("{id:guid}")]
    public async Task<ActionResult<GenericResponse<Guid>>> Delete(
        Guid id, [FromHeader(Name = DraftKeyHeader)] string? draftKey, CancellationToken cancellationToken) =>
        ToResponse(await projectService.DeleteAsync(id, GetAccess(draftKey), cancellationToken));

    /// <summary>Список версий без планов, новые сверху.</summary>
    [HttpGet("{id:guid}/versions")]
    [ProducesResponseType<PagedResponse<List<ProjectVersionListItemDto>>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<GenericResponse<List<ProjectVersionListItemDto>>>> GetVersions(
        Guid id, [FromHeader(Name = DraftKeyHeader)] string? draftKey, [FromQuery] PageQuery page, CancellationToken cancellationToken) =>
        ToResponse(await projectService.GetVersionsAsync(id, GetAccess(draftKey), page, cancellationToken));

    /// <summary>Одна версия с планом.</summary>
    [HttpGet("{id:guid}/versions/{number:int}")]
    public async Task<ActionResult<GenericResponse<ProjectVersionDto>>> GetVersion(
        Guid id, int number, [FromHeader(Name = DraftKeyHeader)] string? draftKey, CancellationToken cancellationToken) =>
        ToResponse(await projectService.GetVersionAsync(id, number, GetAccess(draftKey), cancellationToken));

    /// <summary>Сохраняет ещё один вариант как новую версию.</summary>
    [HttpPost("{id:guid}/versions")]
    [EnableRateLimiting(WebApiRegistration.SavePolicy)]
    public async Task<ActionResult<GenericResponse<ProjectDto>>> AddVersion(
        Guid id, [FromHeader(Name = DraftKeyHeader)] string? draftKey, AddProjectVersionDto dto, CancellationToken cancellationToken) =>
        ToResponse(await projectService.AddVersionAsync(id, GetAccess(draftKey), dto, cancellationToken));

    /// <summary>Сохраняет новую версию с тем же планом и другим оформлением дома. null возвращает прежний вид.</summary>
    [HttpPost("{id:guid}/appearance-versions")]
    [EnableRateLimiting(WebApiRegistration.SavePolicy)]
    public async Task<ActionResult<GenericResponse<ProjectDto>>> AddAppearanceVersion(
        Guid id, [FromHeader(Name = DraftKeyHeader)] string? draftKey, AddAppearanceVersionDto dto, CancellationToken cancellationToken) =>
        ToResponse(await projectService.AddAppearanceVersionAsync(id, GetAccess(draftKey), dto, cancellationToken));

    /// <summary>Забирает черновик в кабинет. Старый ключ после этого не действует.</summary>
    [HttpPost("{id:guid}/claim")]
    [Authorize]
    public async Task<ActionResult<GenericResponse<ProjectDto>>> Claim(
        Guid id, [FromHeader(Name = DraftKeyHeader)] string? draftKey, CancellationToken cancellationToken) =>
        ToResponse(await projectService.ClaimAsync(id, UserId!, draftKey, cancellationToken));

    private ProjectAccess GetAccess(string? draftKey) => new(UserId, draftKey);
}
