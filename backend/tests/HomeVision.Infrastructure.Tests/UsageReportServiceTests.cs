using HomeVision.Application.DTOs;
using HomeVision.Domain.Entities;
using HomeVision.Infrastructure.Data;
using HomeVision.Infrastructure.Jobs;
using Microsoft.EntityFrameworkCore;

namespace HomeVision.Infrastructure.Tests;

public class UsageReportServiceTests
{
    private static readonly DateOnly Date = new(2026, 12, 26);
    private static readonly DateTime Midnight = Date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);

    private readonly AppDbContext _context = new(
        new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    [Fact]
    public async Task Create_RunsOfThreeDays_CountsOnlyGivenDay()
    {
        // Arrange
        _context.AddRange(
            CreateRun(GenerationRunStatus.Success, 9000, Midnight.AddTicks(-1)),
            CreateRun(GenerationRunStatus.Success, 100, Midnight),
            CreateRun(GenerationRunStatus.Success, 200, Midnight.AddHours(12)),
            CreateRun(GenerationRunStatus.Conflict, 3, Midnight.AddHours(13)),
            CreateRun(GenerationRunStatus.NotFound, 1000, Midnight.AddDays(1).AddTicks(-1)),
            CreateRun(GenerationRunStatus.Success, 9000, Midnight.AddDays(1)),
            new Project { CreatedAt = Midnight.AddHours(1) },
            new Project { CreatedAt = Midnight.AddDays(1) });
        await _context.SaveChangesAsync();

        // Act
        await CreateService().CreateAsync(Date, CancellationToken.None);

        // Assert
        var report = await _context.UsageReports.SingleAsync();
        Assert.Equal((Date, 4, 2, 1, 1), (report.Date, report.Runs, report.Succeeded, report.Conflicts, report.NotFound));
        Assert.Equal((325, 1), (report.AverageDurationMs, report.NewProjects));    // 1303 / 4
    }

    [Fact]
    public async Task Create_DayWithoutRuns_SavesZeros()
    {
        // Arrange, Act
        await CreateService().CreateAsync(Date, CancellationToken.None);

        // Assert
        var report = await _context.UsageReports.SingleAsync();
        Assert.Equal((0, 0L), (report.Runs, report.AverageDurationMs));
    }

    // Ф-04
    [Fact]
    public async Task Create_SameDayTwice_UpdatesReport()
    {
        // Arrange
        await CreateService().CreateAsync(Date, CancellationToken.None);
        _context.Add(CreateRun(GenerationRunStatus.Success, 50, Midnight));
        await _context.SaveChangesAsync();

        // Act
        await CreateService().CreateAsync(Date, CancellationToken.None);

        // Assert
        Assert.Equal(1, (await _context.UsageReports.SingleAsync()).Runs);
    }

    [Fact]
    public async Task GetPage_SeveralReports_ReturnsNewestFirst()
    {
        // Arrange
        foreach (var day in new[] { 0, 2, 1 })
            await CreateService().CreateAsync(Date.AddDays(day), CancellationToken.None);

        // Act
        var page = await CreateService().GetPageAsync(new PageQuery { PageSize = 2 }, CancellationToken.None);

        // Assert
        Assert.Equal(3, page.TotalRecords);
        Assert.Equal([Date.AddDays(2), Date.AddDays(1)], page.Data!.Select(r => r.Date));
    }

    [Fact]
    public async Task GetToday_RunsOfTwoDays_CountsTodayAndSavesNothing()
    {
        // Arrange
        var now = DateTime.UtcNow;
        _context.AddRange(
            CreateRun(GenerationRunStatus.Success, 100, now),
            CreateRun(GenerationRunStatus.Conflict, 300, now),
            CreateRun(GenerationRunStatus.Success, 9000, now.AddDays(-1)),
            new Project { CreatedAt = now });
        await _context.SaveChangesAsync();

        // Act
        var today = (await CreateService().GetTodayAsync(CancellationToken.None)).Data!;

        // Assert
        Assert.Equal((DateOnly.FromDateTime(now), 2, 1, 1, 0), (today.Date, today.Runs, today.Succeeded, today.Conflicts, today.NotFound));
        Assert.Equal((200, 1), (today.AverageDurationMs, today.NewProjects));
        Assert.False(await _context.UsageReports.AnyAsync());
    }

    private UsageReportService CreateService() => new(_context);

    private static GenerationRun CreateRun(GenerationRunStatus status, long durationMs, DateTime createdAt) =>
        TestRuns.Create(status, durationMs, createdAt);
}
