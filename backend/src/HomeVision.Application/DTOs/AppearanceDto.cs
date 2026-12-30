namespace HomeVision.Application.DTOs;

/// <summary>
/// Оформление дома снаружи. Коды берутся из каталога catalog.v1.json, длины в мм.
/// Менять у варианта можно только крышу: тип, уклон и свес. Все поля проверяет AppearanceCatalog.
/// </summary>
public class AppearanceDto
{
    /// <summary>Версия формата этой записи.</summary>
    public int? SchemaVersion { get; init; }

    public int? CatalogVersion { get; init; }
    public string? StyleId { get; init; }
    public string? VariantId { get; init; }

    /// <summary>Зерно, по которому выбран вариант: от 0 до 2147483647.</summary>
    public int? AppearanceSeed { get; init; }

    /// <summary>flat, shed, gable или hip.</summary>
    public string? RoofType { get; init; }

    public string? RoofMaterialId { get; init; }

    /// <summary>Подъём крыши на 1000 мм горизонтали.</summary>
    public int? RisePer1000 { get; init; }

    public int? OverhangMm { get; init; }
    public string? WallMaterialId { get; init; }
    public string? AccentMaterialId { get; init; }
    public string? BaseMaterialId { get; init; }
    public string? FrameId { get; init; }
    public string? TrimId { get; init; }
    public string? EntranceId { get; init; }
    public string? LightingId { get; init; }
    public string? DetailVariantId { get; init; }
}
