using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace HomeVision.WebApi.Tests;

public class ApartmentRunTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    // ПТ-12
    [Fact]
    public async Task Create_Apartment65OnlyArea_ReturnsVariantsWithAssumedSizes()
    {
        // Arrange, Act
        var data = await CreateRunAsync(new { mode = "apartment", apartment = new { totalAreaM2 = 65 } });

        // Assert
        Assert.Equal("Success", data["status"]!.GetValue<string>());
        Assert.True(data["brief"]!["isAssumed"]!.GetValue<bool>());
        Assert.Equal(9870, data["brief"]!["widthMm"]!.GetValue<int>());
        var variants = data["variants"]!.AsArray();
        Assert.InRange(variants.Count, 2, 3);
        Assert.Equal(1, variants[0]!["number"]!.GetValue<int>());
        Assert.Equal(5, variants[0]!["plan"]!["floors"]![0]!["rooms"]!.AsArray().Count);
        Assert.True(long.TryParse(data["seed"]!.GetValue<string>(), out _));
    }

    [Fact]
    public async Task Create_Apartment65_ReturnsScoreAndBestVariantFirst()
    {
        // Arrange, Act
        var data = await CreateRunAsync(new { mode = "apartment", apartment = new { totalAreaM2 = 65 } });

        // Assert
        var scores = data["variants"]!.AsArray().Select(v => v!["score"]!.AsObject()).ToList();
        string[] parts = ["doors", "light", "sun", "proportions", "pipes", "areas", "corridors"];
        Assert.All(scores, s => Assert.Equal(parts.Sum(p => s[p]!.GetValue<int>()), s["total"]!.GetValue<int>()));
        Assert.Equal(scores.Max(s => s["total"]!.GetValue<int>()), scores[0]["total"]!.GetValue<int>());
    }

    // ПТ-13
    [Fact]
    public async Task Create_SameSeed_ReturnsSameVariants()
    {
        // Arrange
        var brief = new { mode = "apartment", apartment = new { totalAreaM2 = 65 }, seed = "8412093345120" };

        // Act
        var first = await CreateRunAsync(brief);
        var second = await CreateRunAsync(brief);

        // Assert
        Assert.NotEqual(first["id"]!.GetValue<Guid>(), second["id"]!.GetValue<Guid>());
        Assert.Equal("8412093345120", second["seed"]!.GetValue<string>());
        Assert.Equal(first["variants"]!.ToJsonString(), second["variants"]!.ToJsonString());
    }

    [Fact]
    public async Task GetById_SavedRun_ReturnsSameResult()
    {
        // Arrange
        var created = await CreateRunAsync(new { mode = "apartment", apartment = new { widthMm = 10000, lengthMm = 6500 } });

        // Act
        var response = await factory.CreateClient().GetAsync($"/api/v1/runs/{created["id"]}");

        // Assert
        var body = await JsonAssert.GenericResponseAsync(response, HttpStatusCode.OK);
        Assert.Equal(created.ToJsonString(), body["data"]!.ToJsonString());
        Assert.False(created["brief"]!["isAssumed"]!.GetValue<bool>());
    }

    [Fact]
    public async Task GetById_UnknownRun_ReturnsNotFound()
    {
        // Arrange, Act
        var response = await factory.CreateClient().GetAsync($"/api/v1/runs/{Guid.NewGuid()}");

        // Assert
        await JsonAssert.GenericResponseAsync(response, HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Create_Contradiction_ReturnsConflictWithExplanation()
    {
        // Arrange
        var brief = new
        {
            mode = "apartment",
            apartment = new { totalAreaM2 = 40 },
            rooms = new[] { new { type = "kitchenLiving", desiredAreaM2 = 50 } }
        };

        // Act
        var response = await factory.CreateClient().PostAsJsonAsync("/api/v1/runs", brief);

        // Assert: Conflict — ответ программы, а не сбой, поэтому 200
        var body = await JsonAssert.GenericResponseAsync(response, HttpStatusCode.OK);
        Assert.Equal("Условия противоречат друг другу", body["message"]!.GetValue<string>());
        Assert.Equal("Conflict", body["data"]!["status"]!.GetValue<string>());
        var conflict = Assert.Single(body["data"]!["conflicts"]!.AsArray())!;
        Assert.Equal("rooms_exceed_area", conflict["code"]!.GetValue<string>());
        Assert.Equal(50_000_000, conflict["requiredMm2"]!.GetValue<long>());
        Assert.NotEmpty(conflict["canChange"]!.AsArray());
    }

    [Theory]
    [InlineData("""{ "mode": "apartment" }""", "площадь квартиры")]
    [InlineData("""{ "mode": "apartment", "apartment": { "totalAreaM2": 65 }, "seed": "12,5" }""", "seed")]
    [InlineData("""{ "mode": "apartment", "apartment": { "totalAreaM2": 65 }, "rooms": [{ "type": "bedroom", "count": 99 }] }""", "count")]
    public async Task Create_InvalidApartment_ReturnsBadRequest(string json, string expected)
    {
        // Arrange
        var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");

        // Act
        var response = await factory.CreateClient().PostAsync("/api/v1/runs", content);

        // Assert
        var body = await JsonAssert.GenericResponseAsync(response, HttpStatusCode.BadRequest);
        Assert.Contains(expected, Assert.Single(body["errors"]!.AsArray())!.GetValue<string>());
    }

    private async Task<JsonNode> CreateRunAsync(object brief)
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/api/v1/runs", brief);
        return (await JsonAssert.GenericResponseAsync(response, HttpStatusCode.OK))["data"]!;
    }
}
