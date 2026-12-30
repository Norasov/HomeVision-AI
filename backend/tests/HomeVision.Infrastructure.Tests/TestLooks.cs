using HomeVision.Domain.Planning;

namespace HomeVision.Infrastructure.Tests;

/// <summary>Оформление для проверки хранения. Сочетания здесь не проверяются, это делает AppearanceCatalog.</summary>
internal static class TestLooks
{
    public static Appearance Create(string styleId = "brick", string variantId = "red") => new(
        SchemaVersion: 1, CatalogVersion: 1, styleId, variantId, AppearanceSeed: 2_147_483_647, RoofType: "gable",
        RoofMaterialId: "brick-red", RisePer1000: 800, OverhangMm: 200, WallMaterialId: "brick-red",
        AccentMaterialId: "brick-red", BaseMaterialId: "brick-red", FrameId: "brick-red", TrimId: "brick-red",
        EntranceId: "brick-red", LightingId: "lantern", DetailVariantId: "brick-gold");
}
