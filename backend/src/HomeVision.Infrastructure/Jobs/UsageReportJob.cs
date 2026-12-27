using HomeVision.Application.Interfaces;
using Microsoft.Extensions.Logging;
using Quartz;

namespace HomeVision.Infrastructure.Jobs;

/// <summary>Создаёт отчёт за прошедшие сутки.</summary>
[DisallowConcurrentExecution]
public class UsageReportJob(IUsageReportService reports, ILogger<UsageReportJob> logger) : IJob
{
    public async ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken = default)
    {
        var yesterday = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1);
        await reports.CreateAsync(yesterday, cancellationToken);
        logger.LogInformation("Usage report for {Date} created", yesterday);
    }
}
