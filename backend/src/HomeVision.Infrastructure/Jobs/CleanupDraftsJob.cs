using HomeVision.Application.Interfaces;
using Microsoft.Extensions.Logging;
using Quartz;

namespace HomeVision.Infrastructure.Jobs;

/// <summary>Удаляет черновики гостей, которые не меняли 30 дней. Проекты с владельцем не трогает.</summary>
[DisallowConcurrentExecution]
public class CleanupDraftsJob(IProjectRepository projects, ILogger<CleanupDraftsJob> logger) : IJob
{
    private const int KeepDays = 30;

    public async ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken = default)
    {
        var deleted = await projects.DeleteDraftsAsync(DateTime.UtcNow.AddDays(-KeepDays), cancellationToken);
        logger.LogInformation("Deleted {Count} old drafts", deleted);
    }
}
