namespace HomeVision.Domain.Entities;

public enum GenerationRunStatus
{
    Success,
    Conflict,
    NotFound
}

/// <summary>
/// Запуск генератора. Поля анкеты, настроек и результатов пока хранят готовый JSON,
/// их типы появятся вместе с генератором на этапе 4.
/// </summary>
public class GenerationRun
{
    public Guid Id { get; set; }
    public string? UserId { get; set; }
    public string Brief { get; set; } = "{}";
    public string Settings { get; set; } = "{}";
    public long Seed { get; set; }
    public string GeneratorVersion { get; set; } = "";
    public string TemplatesVersion { get; set; } = "";
    public GenerationRunStatus Status { get; set; }
    public bool IsInterrupted { get; set; }
    public string Variants { get; set; } = "[]";
    public string Conflicts { get; set; } = "[]";
    public string Rejections { get; set; } = "[]";
    public int Attempts { get; set; }
    public long DurationMs { get; set; }
    public DateTime CreatedAt { get; set; }
}
