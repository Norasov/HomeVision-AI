using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using HomeVision.Application.DTOs;
using HomeVision.Application.Services;
using HomeVision.Domain.Planning;

namespace HomeVision.Application.Tests.Services;

public class AppearanceCatalogTests
{
    private static readonly AppearanceCatalog Catalog = new();
    private static readonly JsonNode Cases = JsonNode.Parse(File.ReadAllText("Appearance/cases.json"))!;
    private static readonly Plan House = new(PlanMode.House, [], new Point(1000, 5000), new SitePlan(20_000, 30_000, Side.South, [], []));

    public static TheoryData<string> CaseNames => new(Cases["cases"]!.AsArray().Select(c => c!["name"]!.GetValue<string>()));

    [Theory]
    [MemberData(nameof(CaseNames))]
    public void Validate_ControlCase_NamesWrongField(string name)
    {
        // Arrange
        var item = Cases["cases"]!.AsArray().Single(c => c!["name"]!.GetValue<string>() == name)!;
        var json = Cases["bases"]![item["base"]!.GetValue<string>()]!.DeepClone();
        foreach (var (field, value) in item["change"]!.AsObject())
            json[field] = value?.DeepClone();
        var dto = ToDto(json);

        // Act
        var result = Catalog.Validate(dto, House);

        // Assert
        if (item["field"] is { } wrong)
            Assert.StartsWith($"Поле appearance.{wrong}: ", result.Violation?.Message);
        else
            Assert.Equal(json.ToJsonString(), JsonSerializer.Serialize(result.Value, JsonSerializerOptions.Web), new JsonComparer());
    }

    [Fact]
    public void Validate_EveryCatalogVariant_IsAllowed()
    {
        // Arrange
        var styles = ReadCatalog()["styles"]!.AsArray();

        // Act
        var results = styles
            .SelectMany(s => s!["variants"]!.AsArray().Select(v => Read(s, v!)))
            .Where(dto => dto.StyleId != "legacy")
            .Select(dto => Catalog.Validate(dto, House))
            .ToList();

        // Assert
        Assert.Equal(20, results.Count);
        Assert.All(results, r => Assert.True(r.IsValid, r.Violation?.Message));

        static AppearanceDto Read(JsonNode style, JsonNode variant)
        {
            var json = variant.DeepClone();
            (json["schemaVersion"], json["catalogVersion"], json["appearanceSeed"]) = (1, 1, 0);
            (json["styleId"], json["variantId"]) = (style["id"]!.GetValue<string>(), variant["id"]!.GetValue<string>());
            return ToDto(json);
        }
    }

    // У квартиры нет наружных стен, а у старых домов может не быть участка: рисовать нечего
    [Fact]
    public void Validate_ApartmentOrHouseWithoutSite_IsRejected()
    {
        // Arrange
        var dto = ToDto(Cases["bases"]!["modern"]!);

        // Act
        var apartment = Catalog.Validate(dto, ControlApartment.Create());
        var withoutSite = Catalog.Validate(dto, House with { Site = null });

        // Assert
        Assert.StartsWith("Поле appearance: ", apartment.Violation?.Message);
        Assert.StartsWith("Поле appearance: ", withoutSite.Violation?.Message);
    }

    // Сохранённые проекты ссылаются на первую версию каталога. Новый вид — это новый файл catalog.v2.json
    [Fact]
    public void Catalog_FirstVersion_NeverChanges()
    {
        // Arrange
        var content = JsonSerializer.SerializeToUtf8Bytes(ReadCatalog());

        // Act
        var hash = Convert.ToHexString(SHA256.HashData(content));

        // Assert
        Assert.Equal("1A24AEA7F775618386B408AD9C896B966C087B4413EAE180460672352C6EF542", hash);
    }

    private static AppearanceDto ToDto(JsonNode json) => json.Deserialize<AppearanceDto>(JsonSerializerOptions.Web)!;

    private static JsonNode ReadCatalog()
    {
        using var stream = typeof(AppearanceCatalog).Assembly.GetManifestResourceStream("catalog.v1.json")!;
        return JsonNode.Parse(stream)!;
    }

    private sealed class JsonComparer : IEqualityComparer<string>
    {
        public bool Equals(string? x, string? y) => JsonNode.DeepEquals(JsonNode.Parse(x!), JsonNode.Parse(y!));

        public int GetHashCode(string json) => 0;
    }
}
