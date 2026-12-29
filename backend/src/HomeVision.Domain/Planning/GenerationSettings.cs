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

    /// <summary>На сколько баллов второй и третий вариант могут уступать лучшему.</summary>
    public int MaxScoreGap { get; init; } = 15;

    public int CeilingHeightMm { get; init; } = 2800;
    public int ExternalWallMm { get; init; } = Wall.DefaultExternalThicknessMm;
    public int PartitionMm { get; init; } = Wall.DefaultPartitionThicknessMm;
    public int InteriorDoorWidthMm { get; init; } = 800;
    public int EntranceDoorWidthMm { get; init; } = 1000;
    public int DoorHeightMm { get; init; } = 2100;
    public int WindowWidthMm { get; init; } = 1800;
    public int WindowHeightMm { get; init; } = 1500;
    public int WindowSillMm { get; init; } = 900;

    // Дом и участок
    public int GarageWidthMm { get; init; } = 3500;
    public int CanopyWidthMm { get; init; } = 3000;
    public int ParkingLengthMm { get; init; } = 6000;
    public int PoolWidthMm { get; init; } = 4000;
    public int PoolLengthMm { get; init; } = 8000;
    public int PoolMarginMm { get; init; } = 1500;
    public int TerraceWidthMm { get; init; } = 6000;
    public int TerraceLengthMm { get; init; } = 3000;
    public int DrivewayWidthMm { get; init; } = 3000;

    /// <summary>Наименьшая площадь въезда, если есть гараж или навес.</summary>
    public long DrivewayAreaMm2 { get; init; } = 30_000_000;

    public int HouseMarginMm { get; init; } = 1000;

    /// <summary>Желаемое расстояние от дома до улицы. Если так не помещается, берётся ближайшее возможное.</summary>
    public int FrontYardMm { get; init; } = 5000;

    /// <summary>Желаемое расстояние от дома до гаража и навеса, чтобы они не закрывали окна.</summary>
    public int GarageGapMm { get; init; } = 2000;
    public int StairsWidthMm { get; init; } = 2000;
    public int StairsLengthMm { get; init; } = 4000;

    /// <summary>Толщина перекрытия: пол второго этажа выше первого на неё и высоту потолка.</summary>
    public int FloorSlabMm { get; init; } = 300;
}
