using HomeVision.Domain.Planning;

namespace HomeVision.Domain.Entities;

/// <summary>Сохранённый вариант плана. После создания не меняется.</summary>
public class ProjectVersion
{
    public Guid Id { get; set; }
    public Guid ProjectId { get; set; }
    public Project Project { get; set; } = null!;
    public Guid? RunId { get; set; }
    public GenerationRun? Run { get; set; }
    public int Number { get; set; }

    public Brief Brief { get; set; } = null!;

    public Plan Plan { get; set; } = null!;
    public int SchemaVersion { get; set; }
    public DateTime CreatedAt { get; set; }
}
