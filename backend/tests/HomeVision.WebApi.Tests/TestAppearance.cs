using System.Text.Json.Nodes;

namespace HomeVision.WebApi.Tests;

/// <summary>Готовые сочетания из каталога оформления первой версии.</summary>
internal static class TestAppearance
{
    public static JsonNode Modern(string? field = null, JsonNode? value = null) => Create(field, value, """
        {
          "schemaVersion": 1, "catalogVersion": 1, "styleId": "modern", "variantId": "white", "appearanceSeed": 0,
          "roofType": "flat", "roofMaterialId": "modern-white", "risePer1000": 0, "overhangMm": 450,
          "wallMaterialId": "modern-white", "accentMaterialId": "modern-white", "baseMaterialId": "modern-white",
          "frameId": "modern-white", "trimId": "modern-white", "entranceId": "modern-white", "lightingId": "bar",
          "detailVariantId": "modern-white"
        }
        """);

    /// <summary>Кирпичный фасад, у которого человек сам выбрал крутую крышу и короткий свес.</summary>
    public static JsonNode Brick(string? field = null, JsonNode? value = null) => Create(field, value, """
        {
          "schemaVersion": 1, "catalogVersion": 1, "styleId": "brick", "variantId": "red", "appearanceSeed": 1,
          "roofType": "gable", "roofMaterialId": "brick-red", "risePer1000": 800, "overhangMm": 200,
          "wallMaterialId": "brick-red", "accentMaterialId": "brick-red", "baseMaterialId": "brick-red",
          "frameId": "brick-red", "trimId": "brick-red", "entranceId": "brick-red", "lightingId": "lantern",
          "detailVariantId": "brick-gold"
        }
        """);

    private static JsonNode Create(string? field, JsonNode? value, string json)
    {
        var appearance = JsonNode.Parse(json)!;
        if (field is not null)
            appearance[field] = value;
        return appearance;
    }
}
