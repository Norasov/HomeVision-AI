using System.Net;
using System.Text.Json.Nodes;

namespace HomeVision.WebApi.Tests;

public class DemoControllerTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    // ПТ-06
    [Fact]
    public async Task GetApartment_Always_ReturnsPlanWithAreasFromAppendix()
    {
        // Arrange
        var client = factory.CreateClient();

        // Act
        var response = await client.GetAsync("/api/v1/demo/apartment");

        // Assert
        var body = await JsonAssert.GenericResponseAsync(response, HttpStatusCode.OK);
        var floor = Assert.Single(body["data"]!["floors"]!.AsArray())!;
        Assert.Equal(12, floor["nodes"]!.AsArray().Count);
        Assert.Equal(16, floor["walls"]!.AsArray().Count);
        Assert.Equal(8, floor["openings"]!.AsArray().Count);
        Assert.Equal(
            [26_000_000, 9_787_500, 15_007_500, 6_800_000, 4_600_000],
            floor["rooms"]!.AsArray().Select(r => r!["areaMm2"]!.GetValue<long>()));
    }

    // Образец JSON — раздел 5.8 технического задания
    [Fact]
    public async Task GetApartment_Always_MatchesJsonFromSpecification()
    {
        // Arrange
        var client = factory.CreateClient();

        // Act
        var body = JsonNode.Parse(await client.GetStringAsync("/api/v1/demo/apartment"))!;

        // Assert
        var plan = body["data"]!;
        var floor = plan["floors"]![0]!;
        Assert.Equal(1, plan["schemaVersion"]!.GetValue<int>());
        Assert.Equal("apartment", plan["mode"]!.GetValue<string>());
        Assert.Equal((1, 0, 2800), (
            floor["number"]!.GetValue<int>(),
            floor["elevationMm"]!.GetValue<int>(),
            floor["heightMm"]!.GetValue<int>()));
        AssertContains(floor["nodes"]!, """{ "id": "N5", "x": 4075, "y": 4425 }""");
        AssertContains(floor["walls"]!, """
            { "id": "W14", "from": "N5", "to": "N10", "thicknessMm": 150, "heightMm": 2800, "isExternal": false }
            """);
        AssertContains(floor["openings"]!, """
            { "id": "D2", "wallId": "W14", "type": "door", "offsetMm": 675, "widthMm": 900, "heightMm": 2100, "sillMm": 0 }
            """);
        AssertContains(floor["rooms"]!, """
            {
              "id": "R1", "type": "kitchenLiving", "name": "Кухня-гостиная",
              "desiredAreaMm2": 26000000, "areaMm2": 26000000,
              "anchor": { "x": 2000, "y": 3250 },
              "contour": [{ "x": 0, "y": 0 }, { "x": 4000, "y": 0 }, { "x": 4000, "y": 6500 }, { "x": 0, "y": 6500 }]
            }
            """);
    }

    private static void AssertContains(JsonNode array, string expectedJson)
    {
        var expected = JsonNode.Parse(expectedJson)!;
        var actual = array.AsArray().Single(n => n!["id"]!.GetValue<string>() == expected["id"]!.GetValue<string>());
        Assert.True(JsonNode.DeepEquals(expected, actual), $"Ожидалось {expected}, получено {actual}");
    }
}
