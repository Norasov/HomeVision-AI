using System.Net;

namespace HomeVision.WebApi.Tests;

public class RoomTypesControllerTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task GetAll_SeededDatabase_ReturnsTypesWithSizes()
    {
        // Arrange
        var client = factory.CreateClient();

        // Act
        var response = await client.GetAsync("/api/v1/room-types");

        // Assert
        var body = await JsonAssert.GenericResponseAsync(response, HttpStatusCode.OK);
        var types = body["data"]!.AsArray();
        Assert.Equal(12, types.Count);
        var bathroom = types.Single(t => t!["code"]!.GetValue<string>() == "bathroom")!;
        Assert.Equal("Санузел", bathroom["name"]!.GetValue<string>());
        Assert.Equal(3_500_000, bathroom["minAreaMm2"]!.GetValue<long>());
        Assert.Equal(1500, bathroom["minWidthMm"]!.GetValue<int>());
        Assert.Equal(5_000_000, bathroom["defaultAreaMm2"]!.GetValue<long>());
        Assert.False(bathroom["needsWindow"]!.GetValue<bool>());
    }
}
