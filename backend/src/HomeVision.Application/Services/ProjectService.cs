using AutoMapper;
using HomeVision.Application.DTOs;
using HomeVision.Application.Interfaces;
using HomeVision.Application.Responses;
using HomeVision.Domain.Entities;
using HomeVision.Domain.Planning;
using Microsoft.Extensions.Logging;

namespace HomeVision.Application.Services;

public interface IProjectService
{
    Task<GenericResponse<CreatedProjectDto>> CreateAsync(CreateProjectDto dto, string? userId, CancellationToken cancellationToken);

    /// <summary>Мои проекты, недавно изменённые сверху.</summary>
    Task<GenericResponse<List<ProjectListItemDto>>> GetMineAsync(string userId, ProjectQuery query, CancellationToken cancellationToken);

    /// <summary>Забирает черновик гостя в кабинет, ключ после этого не действует (Б-17).</summary>
    Task<GenericResponse<ProjectDto>> ClaimAsync(Guid id, string userId, string? draftKey, CancellationToken cancellationToken);

    Task<GenericResponse<ProjectDto>> GetAsync(Guid id, ProjectAccess access, CancellationToken cancellationToken);

    Task<GenericResponse<ProjectDto>> UpdateAsync(Guid id, ProjectAccess access, UpdateProjectDto dto, CancellationToken cancellationToken);

    Task<GenericResponse<Guid>> DeleteAsync(Guid id, ProjectAccess access, CancellationToken cancellationToken);

    Task<GenericResponse<List<ProjectVersionListItemDto>>> GetVersionsAsync(
        Guid id, ProjectAccess access, PageQuery page, CancellationToken cancellationToken);

    Task<GenericResponse<ProjectVersionDto>> GetVersionAsync(Guid id, int number, ProjectAccess access, CancellationToken cancellationToken);

    Task<GenericResponse<ProjectDto>> AddVersionAsync(Guid id, ProjectAccess access, AddProjectVersionDto dto, CancellationToken cancellationToken);

    /// <summary>Новая версия с планом выбранной версии и другим оформлением. Запуск генератора не нужен.</summary>
    Task<GenericResponse<ProjectDto>> AddAppearanceVersionAsync(
        Guid id, ProjectAccess access, AddAppearanceVersionDto dto, CancellationToken cancellationToken);
}

/// <summary>Проекты гостя и пользователя: доступ, версии, перенос черновика и защита от одновременных правок.</summary>
public class ProjectService(
    IProjectRepository projects, IGenerationRunRepository runs, AppearanceCatalog catalog, IMapper mapper,
    ILogger<ProjectService> logger) : IProjectService
{
    public async Task<GenericResponse<CreatedProjectDto>> CreateAsync(CreateProjectDto dto, string? userId, CancellationToken cancellationToken)
    {
        var (version, code, error) = await CreateVersionAsync(
            dto.RunId!.Value, dto.VariantNumber!.Value, dto.Appearance, number: 1, userId, cancellationToken);
        if (version is null)
            return GenericResponse<CreatedProjectDto>.Fail(code, error);

        var draftKey = userId is null ? DraftKey.Create() : null;    // владельцу ключ не нужен
        var now = DateTime.UtcNow;
        var project = new Project
        {
            OwnerId = userId,
            DraftKeyHash = draftKey is null ? null : DraftKey.GetHash(draftKey),
            Title = dto.Title!.Trim(),
            Mode = version.Plan.Mode,
            CurrentVersionNumber = version.Number,
            Revision = 1,
            CreatedAt = now,
            UpdatedAt = now,
            Versions = [version]
        };
        projects.Add(project);
        await projects.TrySaveAsync(cancellationToken);
        logger.LogInformation("Project {ProjectId} created", project.Id);

        return GenericResponse<CreatedProjectDto>.Ok(
            new CreatedProjectDto { Id = project.Id, Revision = project.Revision, DraftKey = draftKey }, code: 201);
    }

    public async Task<GenericResponse<ProjectDto>> GetAsync(Guid id, ProjectAccess access, CancellationToken cancellationToken) =>
        await FindProjectAsync(id, access, cancellationToken) is { } project
            ? GenericResponse<ProjectDto>.Ok(await ToDtoAsync(project, cancellationToken))
            : NotFound<ProjectDto>();

    public async Task<GenericResponse<List<ProjectListItemDto>>> GetMineAsync(
        string userId, ProjectQuery query, CancellationToken cancellationToken) =>
        await projects.GetPageAsync(userId, query, cancellationToken);

    public async Task<GenericResponse<ProjectDto>> ClaimAsync(
        Guid id, string userId, string? draftKey, CancellationToken cancellationToken)
    {
        // Без UserId подходит только ключ, поэтому свой или чужой готовый проект второй раз не забрать
        var project = await FindProjectAsync(id, new ProjectAccess(UserId: null, draftKey), cancellationToken);
        if (project is null)
            return NotFound<ProjectDto>();

        // Одно сохранение — одна транзакция. Из двух одновременных claim второй остановит Revision
        project.OwnerId = userId;
        project.DraftKeyHash = null;
        return await SaveChangesAsync(project, code: 200, cancellationToken);
    }

    public async Task<GenericResponse<ProjectDto>> UpdateAsync(
        Guid id, ProjectAccess access, UpdateProjectDto dto, CancellationToken cancellationToken)
    {
        var project = await FindProjectAsync(id, access, cancellationToken);
        if (project is null)
            return NotFound<ProjectDto>();
        if (project.Revision != dto.Revision)
            return Outdated();

        project.Title = dto.Title!.Trim();
        return await SaveChangesAsync(project, code: 200, cancellationToken);
    }

    public async Task<GenericResponse<Guid>> DeleteAsync(Guid id, ProjectAccess access, CancellationToken cancellationToken)
    {
        var project = await FindProjectAsync(id, access, cancellationToken);
        if (project is null)
            return NotFound<Guid>();

        projects.Remove(project);    // версии удаляет сама база (Cascade)
        return await projects.TrySaveAsync(cancellationToken)
            ? GenericResponse<Guid>.Ok(id)
            : GenericResponse<Guid>.Fail(409, OutdatedMessage);
    }

    public async Task<GenericResponse<List<ProjectVersionListItemDto>>> GetVersionsAsync(
        Guid id, ProjectAccess access, PageQuery page, CancellationToken cancellationToken) =>
        await FindProjectAsync(id, access, cancellationToken) is null
            ? NotFound<List<ProjectVersionListItemDto>>()
            : await projects.GetVersionsAsync(id, page, cancellationToken);

    public async Task<GenericResponse<ProjectVersionDto>> GetVersionAsync(
        Guid id, int number, ProjectAccess access, CancellationToken cancellationToken)
    {
        if (await FindProjectAsync(id, access, cancellationToken) is null)
            return NotFound<ProjectVersionDto>();

        return await projects.FindVersionAsync(id, number, cancellationToken) is { } version
            ? GenericResponse<ProjectVersionDto>.Ok(mapper.Map<ProjectVersionDto>(version))
            : GenericResponse<ProjectVersionDto>.Fail(404, VersionNotFoundMessage);
    }

    public async Task<GenericResponse<ProjectDto>> AddVersionAsync(
        Guid id, ProjectAccess access, AddProjectVersionDto dto, CancellationToken cancellationToken)
    {
        var project = await FindProjectAsync(id, access, cancellationToken);
        if (project is null)
            return NotFound<ProjectDto>();
        if (project.Revision != dto.Revision)
            return Outdated();

        var (version, code, error) = await CreateVersionAsync(
            dto.RunId!.Value, dto.VariantNumber!.Value, dto.Appearance, project.CurrentVersionNumber + 1, access.UserId, cancellationToken);
        return version is null
            ? GenericResponse<ProjectDto>.Fail(code, error)
            : await SaveVersionAsync(project, version, cancellationToken);
    }

    public async Task<GenericResponse<ProjectDto>> AddAppearanceVersionAsync(
        Guid id, ProjectAccess access, AddAppearanceVersionDto dto, CancellationToken cancellationToken)
    {
        var project = await FindProjectAsync(id, access, cancellationToken);
        if (project is null)
            return NotFound<ProjectDto>();
        if (project.Revision != dto.Revision)
            return Outdated();
        if (await projects.FindVersionAsync(id, dto.SourceVersionNumber!.Value, cancellationToken) is not { } source)
            return GenericResponse<ProjectDto>.Fail(404, VersionNotFoundMessage);

        var appearance = dto.Appearance is null ? null : catalog.Validate(dto.Appearance, source.Plan);
        if (appearance is { IsValid: false })
            return GenericResponse<ProjectDto>.Fail(400, appearance.Violation!.Message);

        // Меняется только оформление. Происхождение плана наследуется, поэтому перекрашенная копия остаётся копией
        var version = new ProjectVersion
        {
            RunId = source.RunId,
            Number = project.CurrentVersionNumber + 1,
            Brief = source.Brief,
            Plan = source.Plan,
            Appearance = appearance?.Value,
            IsDerivedFromListing = source.IsDerivedFromListing,
            SchemaVersion = source.SchemaVersion
        };
        return await SaveVersionAsync(project, version, cancellationToken);
    }

    /// <summary>
    /// Проект с владельцем открывает только владелец (Б-13), черновик — только ключ.
    /// Отказ не отличается от несуществующего проекта, чтобы не раскрывать, что проект есть.
    /// </summary>
    private async Task<Project?> FindProjectAsync(Guid id, ProjectAccess access, CancellationToken cancellationToken)
    {
        var project = await projects.FindAsync(id, cancellationToken);
        if (project is null)
            return null;

        var isAllowed = project.OwnerId is null
            ? DraftKey.Matches(access.DraftKey, project.DraftKeyHash)
            : project.OwnerId == access.UserId;
        if (isAllowed)
            return project;

        logger.LogWarning("Access to project {ProjectId} denied", id);
        return null;
    }

    /// <summary>Копирует анкету и план из запуска: после удаления запуска версия не изменится (ПТ-16).</summary>
    private async Task<(ProjectVersion? Version, int Code, string Error)> CreateVersionAsync(
        Guid runId, int variantNumber, AppearanceDto? appearanceDto, int number, string? userId, CancellationToken cancellationToken)
    {
        var run = await runs.FindAsync(runId, cancellationToken);
        if (run is null || !run.IsVisibleTo(userId))
            return (null, 404, "Запуск не найден.");
        if (variantNumber < 1 || variantNumber > run.Variants.Count)
            return (null, 400, $"В запуске нет варианта {variantNumber}.");

        var plan = run.Variants[variantNumber - 1];
        var appearance = appearanceDto is null ? null : catalog.Validate(appearanceDto, plan);
        if (appearance is { IsValid: false })
            return (null, 400, appearance.Violation!.Message);

        var version = new ProjectVersion
        {
            RunId = run.Id,
            Number = number,
            Brief = run.Brief,
            Plan = plan,
            Appearance = appearance?.Value,
            SchemaVersion = PlanDto.CurrentSchemaVersion
        };
        return (version, 0, "");
    }

    private Task<GenericResponse<ProjectDto>> SaveVersionAsync(Project project, ProjectVersion version, CancellationToken cancellationToken)
    {
        project.Versions.Add(version);
        project.CurrentVersionNumber = version.Number;
        project.Mode = version.Plan.Mode;
        return SaveChangesAsync(project, code: 201, cancellationToken);
    }

    private async Task<GenericResponse<ProjectDto>> SaveChangesAsync(Project project, int code, CancellationToken cancellationToken)
    {
        project.Revision++;
        project.UpdatedAt = DateTime.UtcNow;
        return await projects.TrySaveAsync(cancellationToken)
            ? GenericResponse<ProjectDto>.Ok(await ToDtoAsync(project, cancellationToken), code: code)
            : Outdated();
    }

    private async Task<ProjectDto> ToDtoAsync(Project project, CancellationToken cancellationToken)
    {
        var version = await projects.FindVersionAsync(project.Id, project.CurrentVersionNumber, cancellationToken)
            ?? throw new InvalidOperationException($"Project {project.Id} has no version {project.CurrentVersionNumber}.");
        var dto = mapper.Map<ProjectDto>(project);
        dto.Plan = mapper.Map<PlanDto>(version.Plan);
        dto.Appearance = mapper.Map<AppearanceDto?>(version.Appearance);
        return dto;
    }

    private const string VersionNotFoundMessage = "Версия не найдена.";
    private const string OutdatedMessage = "Проект уже изменён. Откройте его заново и повторите.";

    private static GenericResponse<T> NotFound<T>() => GenericResponse<T>.Fail(404, "Проект не найден.");

    private static GenericResponse<ProjectDto> Outdated() => GenericResponse<ProjectDto>.Fail(409, OutdatedMessage);
}
