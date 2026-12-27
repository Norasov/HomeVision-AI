using HomeVision.Domain.Planning;

namespace HomeVision.Domain.Entities;

public enum GenerationRunStatus
{
    Success,
    Conflict,
    NotFound
}

/// <summary>Запуск генератора. Хранит всё, что нужно для точного повтора (ПВ-05).</summary>
public class GenerationRun
{
    public Guid Id { get; set; }
    public string? UserId { get; set; }
    public Brief Brief { get; set; } = null!;
    public GenerationSettings Settings { get; set; } = null!;
    public long Seed { get; set; }
    public string GeneratorVersion { get; set; } = "";
    public string TemplatesVersion { get; set; } = "";
    public GenerationRunStatus Status { get; set; }
    public bool IsInterrupted { get; set; }
    public IReadOnlyList<Plan> Variants { get; set; } = [];
    public IReadOnlyList<Conflict> Conflicts { get; set; } = [];
    public IReadOnlyList<Rejection> Rejections { get; set; } = [];
    public int Attempts { get; set; }
    public long DurationMs { get; set; }
    public DateTime CreatedAt { get; set; }

    /// <summary>Запуск пользователя виден только ему, анонимный — всем, кто знает его Id.</summary>
    public bool IsVisibleTo(string? userId) => UserId is null || UserId == userId;
}
