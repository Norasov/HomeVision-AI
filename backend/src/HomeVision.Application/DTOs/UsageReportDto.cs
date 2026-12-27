namespace HomeVision.Application.DTOs;

/// <summary>Итоги одних суток по UTC.</summary>
public class UsageReportDto
{
    public DateOnly Date { get; init; }
    public int Runs { get; init; }
    public int Succeeded { get; init; }
    public int Conflicts { get; init; }
    public int NotFound { get; init; }
    public long AverageDurationMs { get; init; }
    public int NewProjects { get; init; }
}
