namespace HomeVision.Domain.Entities;

/// <summary>Итоги одних суток.</summary>
public class UsageReport
{
    public Guid Id { get; set; }
    public DateOnly Date { get; set; }
    public int Runs { get; set; }
    public int Succeeded { get; set; }
    public int Conflicts { get; set; }
    public int NotFound { get; set; }
    public long AverageDurationMs { get; set; }
    public int NewProjects { get; set; }
}
