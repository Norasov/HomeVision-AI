using AutoMapper;
using HomeVision.Application.DTOs;
using HomeVision.Application.Interfaces;
using HomeVision.Application.Responses;
using HomeVision.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace HomeVision.Application.Services;

public interface IProjectService
{
    Task<GenericResponse<CreatedProjectDto>> CreateAsync(CreateProjectDto dto, CancellationToken cancellationToken);

    Task<GenericResponse<ProjectDto>> GetAsync(Guid id, string? draftKey, CancellationToken cancellationToken);

    Task<GenericResponse<ProjectDto>> UpdateAsync(Guid id, string? draftKey, UpdateProjectDto dto, CancellationToken cancellationToken);

    Task<GenericResponse<Guid>> DeleteAsync(Guid id, string? draftKey, CancellationToken cancellationToken);

    Task<GenericResponse<List<ProjectVersionListItemDto>>> GetVersionsAsync(Guid id, string? draftKey, CancellationToken cancellationToken);

    Task<GenericResponse<ProjectVersionDto>> GetVersionAsync(Guid id, int number, string? draftKey, CancellationToken cancellationToken);

    Task<GenericResponse<ProjectDto>> AddVersionAsync(Guid id, string? draftKey, AddProjectVersionDto dto, CancellationToken cancellationToken);
}

/// <summary>Проекты гостя: доступ по ключу черновика, версии и защита от одновременных правок.</summary>
public class ProjectService(
    IProjectRepository projects, IGenerationRunRepository runs, IMapper mapper, ILogger<ProjectService> logger) : IProjectService
{
    public async Task<GenericResponse<CreatedProjectDto>> CreateAsync(CreateProjectDto dto, CancellationToken cancellationToken)
    {
        var (version, code, error) = await CreateVersionAsync(dto.RunId!.Value, dto.VariantNumber!.Value, number: 1, cancellationToken);
        if (version is null)
            return GenericResponse<CreatedProjectDto>.Fail(code, error);

        var draftKey = DraftKey.Create();
        var now = DateTime.UtcNow;
        var project = new Project
        {
            DraftKeyHash = DraftKey.GetHash(draftKey),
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

    public async Task<GenericResponse<ProjectDto>> GetAsync(Guid id, string? draftKey, CancellationToken cancellationToken) =>
        await FindProjectAsync(id, draftKey, cancellationToken) is { } project
            ? GenericResponse<ProjectDto>.Ok(await ToDtoAsync(project, cancellationToken))
            : NotFound<ProjectDto>();

    public async Task<GenericResponse<ProjectDto>> UpdateAsync(
        Guid id, string? draftKey, UpdateProjectDto dto, CancellationToken cancellationToken)
    {
        var project = await FindProjectAsync(id, draftKey, cancellationToken);
        if (project is null)
            return NotFound<ProjectDto>();
        if (project.Revision != dto.Revision)
            return Outdated();

        project.Title = dto.Title!.Trim();
        return await SaveChangesAsync(project, code: 200, cancellationToken);
    }

    public async Task<GenericResponse<Guid>> DeleteAsync(Guid id, string? draftKey, CancellationToken cancellationToken)
    {
        var project = await FindProjectAsync(id, draftKey, cancellationToken);
        if (project is null)
            return NotFound<Guid>();

        projects.Remove(project);    // версии удаляет сама база (Cascade)
        return await projects.TrySaveAsync(cancellationToken)
            ? GenericResponse<Guid>.Ok(id)
            : GenericResponse<Guid>.Fail(409, OutdatedMessage);
    }

    public async Task<GenericResponse<List<ProjectVersionListItemDto>>> GetVersionsAsync(
        Guid id, string? draftKey, CancellationToken cancellationToken) =>
        await FindProjectAsync(id, draftKey, cancellationToken) is null
            ? NotFound<List<ProjectVersionListItemDto>>()
            : GenericResponse<List<ProjectVersionListItemDto>>.Ok(await projects.GetVersionsAsync(id, cancellationToken));

    public async Task<GenericResponse<ProjectVersionDto>> GetVersionAsync(
        Guid id, int number, string? draftKey, CancellationToken cancellationToken)
    {
        if (await FindProjectAsync(id, draftKey, cancellationToken) is null)
            return NotFound<ProjectVersionDto>();

        return await projects.FindVersionAsync(id, number, cancellationToken) is { } version
            ? GenericResponse<ProjectVersionDto>.Ok(mapper.Map<ProjectVersionDto>(version))
            : GenericResponse<ProjectVersionDto>.Fail(404, "Версия не найдена.");
    }

    public async Task<GenericResponse<ProjectDto>> AddVersionAsync(
        Guid id, string? draftKey, AddProjectVersionDto dto, CancellationToken cancellationToken)
    {
        var project = await FindProjectAsync(id, draftKey, cancellationToken);
        if (project is null)
            return NotFound<ProjectDto>();
        if (project.Revision != dto.Revision)
            return Outdated();

        var (version, code, error) = await CreateVersionAsync(
            dto.RunId!.Value, dto.VariantNumber!.Value, project.CurrentVersionNumber + 1, cancellationToken);
        if (version is null)
            return GenericResponse<ProjectDto>.Fail(code, error);

        project.Versions.Add(version);
        project.CurrentVersionNumber = version.Number;
        project.Mode = version.Plan.Mode;
        return await SaveChangesAsync(project, code: 201, cancellationToken);
    }

    /// <summary>Неверный ключ и несуществующий проект дают одинаковый ответ, чтобы не раскрывать, что проект есть.</summary>
    private async Task<Project?> FindProjectAsync(Guid id, string? draftKey, CancellationToken cancellationToken)
    {
        var project = await projects.FindAsync(id, cancellationToken);
        if (project is null || DraftKey.Matches(draftKey, project.DraftKeyHash))
            return project;

        logger.LogWarning("Access to project {ProjectId} denied", id);
        return null;
    }

    /// <summary>Копирует анкету и план из запуска: после удаления запуска версия не изменится (ПТ-16).</summary>
    private async Task<(ProjectVersion? Version, int Code, string Error)> CreateVersionAsync(
        Guid runId, int variantNumber, int number, CancellationToken cancellationToken)
    {
        var run = await runs.FindAsync(runId, cancellationToken);
        if (run is null)
            return (null, 404, "Запуск не найден.");
        if (variantNumber < 1 || variantNumber > run.Variants.Count)
            return (null, 400, $"В запуске нет варианта {variantNumber}.");

        var version = new ProjectVersion
        {
            RunId = run.Id,
            Number = number,
            Brief = run.Brief,
            Plan = run.Variants[variantNumber - 1],
            SchemaVersion = PlanDto.CurrentSchemaVersion
        };
        return (version, 0, "");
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
        return dto;
    }

    private const string OutdatedMessage = "Проект уже изменён. Откройте его заново и повторите.";

    private static GenericResponse<T> NotFound<T>() => GenericResponse<T>.Fail(404, "Проект не найден.");

    private static GenericResponse<ProjectDto> Outdated() => GenericResponse<ProjectDto>.Fail(409, OutdatedMessage);
}
