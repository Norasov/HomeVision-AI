namespace HomeVision.Domain.Planning;

/// <summary>Настройки генератора, раздел Generator в appsettings.json. Сохраняются вместе с запуском (ПВ-05).</summary>
public sealed record GenerationSettings
{
    public int MaxAttempts { get; init; } = 3000;

    /// <summary>Аварийное ограничение (ПВ-02, Н-02). Обычно поиск заканчивается раньше.</summary>
    public int TimeLimitMs { get; init; } = 10_000;

    /// <summary>Сколько кандидатов проверяется одновременно. На результат не влияет (ПВ-06).</summary>
    public int Parallelism { get; init; } = 4;

    public int MaxVariants { get; init; } = 3;

    /// <summary>Два плана почти одинаковы, если центры всех комнат сдвинуты меньше чем на это расстояние.</summary>
    public int MinCenterShiftMm { get; init; } = 1000;

    public int CeilingHeightMm { get; init; } = 2800;
    public int ExternalWallMm { get; init; } = Wall.DefaultExternalThicknessMm;
    public int PartitionMm { get; init; } = Wall.DefaultPartitionThicknessMm;
    public int InteriorDoorWidthMm { get; init; } = 800;
    public int EntranceDoorWidthMm { get; init; } = 1000;
    public int DoorHeightMm { get; init; } = 2100;
    public int WindowWidthMm { get; init; } = 1800;
    public int WindowHeightMm { get; init; } = 1500;
    public int WindowSillMm { get; init; } = 900;
}
