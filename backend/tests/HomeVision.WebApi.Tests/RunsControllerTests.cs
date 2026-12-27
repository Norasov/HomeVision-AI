using System.Net;
using System.Net.Http.Json;
using System.Text;

namespace HomeVision.WebApi.Tests;

public class RunsControllerTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    // ПТ-07
    [Fact]
    public async Task Create_BriefWithoutMode_ReturnsBadRequestWithErrors()
    {
        // Arrange
        var client = factory.CreateClient();

        // Act
        var response = await client.PostAsJsonAsync("/api/v1/runs", new { });

        // Assert
        var body = await JsonAssert.GenericResponseAsync(response, HttpStatusCode.BadRequest);
        var error = Assert.Single(body["errors"]!.AsArray())!.GetValue<string>();
        Assert.Contains("mode", error);
    }

    [Theory]
    [InlineData("""{ "mode": "castle" }""")]     // неизвестный режим
    [InlineData("""{ "mode": 7 }""")]            // число вместо названия
    [InlineData("""{ "mode": """)]               // оборванный JSON
    [InlineData("")]                             // пустое тело
    [InlineData("null")]
    public async Task Create_UnreadableBrief_ReturnsBadRequestWithoutInternals(string json)
    {
        // Arrange
        var client = factory.CreateClient();
        var content = new StringContent(json, Encoding.UTF8, "application/json");

        // Act
        var response = await client.PostAsync("/api/v1/runs", content);

        // Assert
        var body = await JsonAssert.GenericResponseAsync(response, HttpStatusCode.BadRequest);
        var error = Assert.Single(body["errors"]!.AsArray())!.GetValue<string>();
        Assert.DoesNotContain("HomeVision", error);
        Assert.DoesNotContain("LineNumber", error);
    }

    // Временно, до генератора дома на этапе 6
    [Fact]
    public async Task Create_HouseBrief_ReturnsNotImplemented()
    {
        // Arrange
        var client = factory.CreateClient();

        // Act
        var response = await client.PostAsJsonAsync("/api/v1/runs", new { mode = "house" });

        // Assert
        await JsonAssert.GenericResponseAsync(response, HttpStatusCode.NotImplemented);
    }
}
