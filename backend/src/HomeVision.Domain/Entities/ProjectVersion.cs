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

    /// <summary>Анкета в виде JSON, тип появится на этапе 4.</summary>
    public string Brief { get; set; } = "{}";

    public Plan Plan { get; set; } = null!;
    public int SchemaVersion { get; set; }
    public DateTime CreatedAt { get; set; }
}
