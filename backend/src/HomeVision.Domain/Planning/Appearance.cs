namespace HomeVision.Domain.Planning;

/// <summary>
/// Оформление дома снаружи: коды из каталога и числа. Рисует по ним сайт, на план они не влияют.
/// Записывается итог вместе с ручными правками, поэтому дом выглядит так же и после смены каталога.
/// Пустое значение у версии проекта — прежний вид дома.
/// </summary>
public sealed record Appearance(
    int SchemaVersion,
    int CatalogVersion,
    string StyleId,
    string VariantId,
    int AppearanceSeed,
    string RoofType,
    string RoofMaterialId,
    int RisePer1000,
    int OverhangMm,
    string WallMaterialId,
    string AccentMaterialId,
    string BaseMaterialId,
    string FrameId,
    string TrimId,
    string EntranceId,
    string LightingId,
    string DetailVariantId);
