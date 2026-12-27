using HomeVision.Application.DTOs;
using HomeVision.Application.Interfaces;
using HomeVision.Application.Responses;
using HomeVision.Domain.Entities;
using HomeVision.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace HomeVision.Infrastructure.Jobs;

public class UsageReportService(AppDbContext context) : IUsageReportService
{
    public async Task CreateAsync(DateOnly date, CancellationToken cancellationToken)
    {
        var from = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var to = from.AddDays(1);

        // Без запусков за сутки групп нет, и totals пустой
        var totals = await context.GenerationRuns
            .Where(r => r.CreatedAt >= from && r.CreatedAt < to)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Runs = g.Count(),
                Succeeded = g.Count(r => r.Status == GenerationRunStatus.Success),
                Conflicts = g.Count(r => r.Status == GenerationRunStatus.Conflict),
                NotFound = g.Count(r => r.Status == GenerationRunStatus.NotFound),
                AverageDurationMs = g.Average(r => r.DurationMs)
            })
            .SingleOrDefaultAsync(cancellationToken);

        var report = await context.UsageReports.SingleOrDefaultAsync(r => r.Date == date, cancellationToken);
        if (report is null)
        {
            report = new UsageReport { Date = date };
            context.UsageReports.Add(report);
        }

        report.Runs = totals?.Runs ?? 0;
        report.Succeeded = totals?.Succeeded ?? 0;
        report.Conflicts = totals?.Conflicts ?? 0;
        report.NotFound = totals?.NotFound ?? 0;
        report.AverageDurationMs = (long)(totals?.AverageDurationMs ?? 0);
        report.NewProjects = await context.Projects.CountAsync(p => p.CreatedAt >= from && p.CreatedAt < to, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);
    }

    public Task<PagedResponse<List<UsageReportDto>>> GetPageAsync(PageQuery page, CancellationToken cancellationToken) =>
        context.UsageReports
            .Select(r => new UsageReportDto
            {
                Date = r.Date,
                Runs = r.Runs,
                Succeeded = r.Succeeded,
                Conflicts = r.Conflicts,
                NotFound = r.NotFound,
                AverageDurationMs = r.AverageDurationMs,
                NewProjects = r.NewProjects
            })
            .OrderByDescending(r => r.Date)
            .ToPagedResponseAsync(page, cancellationToken);
}
