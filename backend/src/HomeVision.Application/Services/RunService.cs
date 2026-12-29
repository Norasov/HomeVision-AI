using System.Diagnostics;
using System.Globalization;
using AutoMapper;
using HomeVision.Application.DTOs;
using HomeVision.Application.Generation;
using HomeVision.Application.Interfaces;
using HomeVision.Application.Responses;
using HomeVision.Domain.Entities;
using HomeVision.Domain.Planning;
using Microsoft.Extensions.Logging;

namespace HomeVision.Application.Services;

public interface IRunService
{
    Task<GenericResponse<GenerationRunDto>> CreateAsync(BriefDto dto, string? userId, CancellationToken cancellationToken);

    Task<GenericResponse<GenerationRunDto>> GetAsync(Guid id, string? userId, CancellationToken cancellationToken);
}

/// <summary>Проверяет анкету, запускает генератор и сохраняет результат.</summary>
public class RunService(
    IGenerationRunRepository runs, IRoomTypeRepository roomTypes, IPlanGenerator generator, GenerationQueue queue,
    IMapper mapper, ILogger<RunService> logger) : IRunService
{
    public async Task<GenericResponse<GenerationRunDto>> CreateAsync(BriefDto dto, string? userId, CancellationToken cancellationToken)
    {
        // Случайный seed сохраняется, поэтому и такой запуск можно повторить
        var seed = Random.Shared.NextInt64();
        if (dto.Seed is not null
            && !long.TryParse(dto.Seed, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out seed))
        {
            return GenericResponse<GenerationRunDto>.Fail(400, "Поле seed должно быть целым числом.");
        }

        var types = await roomTypes.GetAllAsync(cancellationToken);
        var (brief, errors) = dto.Mode == PlanMode.House
            ? HouseBriefFactory.Create(dto, types, generator.Settings)
            : BriefFactory.CreateApartment(dto, types);
        if (brief is null)
            return GenericResponse<GenerationRunDto>.Fail(400, [.. errors]);

        var startedAt = 0L;    // ожидание в очереди в длительность запуска не входит
        var result = await queue.RunAsync(() =>
        {
            startedAt = Stopwatch.GetTimestamp();
            return generator.Generate(brief, seed, cancellationToken);
        }, cancellationToken);
        if (result is null)
        {
            logger.LogWarning("Run rejected: the generator is busy");
            return GenericResponse<GenerationRunDto>.Fail(503, "Сервер занят: слишком много людей создают планировки. Повторите через минуту.");
        }

        var run = new GenerationRun
        {
            UserId = userId,
            Brief = brief,
            Settings = generator.Settings,
            Seed = seed,
            GeneratorVersion = PlanGenerator.Version,
            TemplatesVersion = TemplateLayoutStrategy.TemplatesVersion,
            Status = result.Status,
            IsInterrupted = result.IsInterrupted,
            Variants = result.Variants,
            Conflicts = result.Conflicts,
            Rejections = result.Rejections,
            Attempts = result.Attempts,
            DurationMs = (long)Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds
        };
        await runs.AddAsync(run, cancellationToken);

        logger.LogInformation("Run {RunId} finished: {Status} in {DurationMs} ms", run.Id, run.Status, run.DurationMs);
        foreach (var rejection in result.Rejections)
            logger.LogDebug("Run {RunId}: {Count} candidates rejected by {Rule}", run.Id, rejection.Count, rejection.Code);

        return ToResponse(run);
    }

    public async Task<GenericResponse<GenerationRunDto>> GetAsync(Guid id, string? userId, CancellationToken cancellationToken) =>
        await runs.FindAsync(id, cancellationToken) is { } run && run.IsVisibleTo(userId)
            ? ToResponse(run)
            : GenericResponse<GenerationRunDto>.Fail(404, "Запуск не найден.");

    /// <summary>Противоречие и пустой результат — это ответы программы, а не сбой, поэтому код всегда 200.</summary>
    private GenericResponse<GenerationRunDto> ToResponse(GenerationRun run) => GenericResponse<GenerationRunDto>.Ok(
        mapper.Map<GenerationRunDto>(run),
        run.Status switch
        {
            GenerationRunStatus.Conflict => "Условия противоречат друг другу",
            GenerationRunStatus.NotFound => "Подходящая планировка не найдена",
            _ => "Success"
        });
}
