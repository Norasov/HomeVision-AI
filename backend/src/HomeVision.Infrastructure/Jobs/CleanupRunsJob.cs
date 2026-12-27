using HomeVision.Application.Interfaces;
using Microsoft.Extensions.Logging;
using Quartz;

namespace HomeVision.Infrastructure.Jobs;

/// <summary>Удаляет запуски старше 7 дней, если их план никто не сохранил в проект.</summary>
[DisallowConcurrentExecution]
public class CleanupRunsJob(IGenerationRunRepository runs, ILogger<CleanupRunsJob> logger) : IJob
{
    private const int KeepDays = 7;

    public async ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken = default)
    {
        var deleted = await runs.DeleteUnusedAsync(DateTime.UtcNow.AddDays(-KeepDays), cancellationToken);
        logger.LogInformation("Deleted {Count} old runs", deleted);
    }
}
