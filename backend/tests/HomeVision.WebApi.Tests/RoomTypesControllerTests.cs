using System.Net;
using System.Net.Http.Json;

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

    // К-02: сразу после изменения справочник отдаёт новые размеры, а не старые из кэша
    [Fact]
    public async Task Update_Admin_ChangesSizesAndClearsCache()
    {
        // Arrange: свой экземпляр, чтобы не изменить справочник другим тестам
        using var own = new ApiFactory();
        var admin = await own.LoginAsync(ApiFactory.AdminEmail);
        await admin.GetAsync("/api/v1/room-types");

        // Act
        var response = await admin.PutAsJsonAsync(BathroomPath, CreateSizes(4_000_000, 6_000_000));

        // Assert
        var updated = (await JsonAssert.GenericResponseAsync(response, HttpStatusCode.OK))["data"]!;
        Assert.Equal("bathroom", updated["code"]!.GetValue<string>());
        var types = await JsonAssert.GenericResponseAsync(await admin.GetAsync("/api/v1/room-types"), HttpStatusCode.OK);
        var bathroom = types["data"]!.AsArray().Single(t => t!["code"]!.GetValue<string>() == "bathroom")!;
        Assert.Equal(4_000_000, bathroom["minAreaMm2"]!.GetValue<long>());
        Assert.Equal(1600, bathroom["minWidthMm"]!.GetValue<int>());
    }

    [Theory]
    [InlineData(BathroomPath, 5_000_000, 4_000_000, HttpStatusCode.BadRequest)]    // минимум больше площади по умолчанию
    [InlineData(BathroomPath, -1, 4_000_000, HttpStatusCode.BadRequest)]
    [InlineData(BathroomPath, 1, 9_000_000_000_000, HttpStatusCode.BadRequest)]
    [InlineData("/api/v1/room-types/00000000-0000-0000-0000-000000000099", 1, 2, HttpStatusCode.NotFound)]
    public async Task Update_InvalidRequest_IsRejected(string path, long minAreaMm2, long defaultAreaMm2, HttpStatusCode expected)
    {
        // Arrange
        var admin = await factory.LoginAsync(ApiFactory.AdminEmail);

        // Act
        var response = await admin.PutAsJsonAsync(path, CreateSizes(minAreaMm2, defaultAreaMm2));

        // Assert
        await JsonAssert.GenericResponseAsync(response, expected);
    }

    [Fact]
    public async Task Update_Customer_ReturnsForbidden()
    {
        // Arrange
        var customer = await factory.CreateUserClientAsync();

        // Act
        var response = await customer.PutAsJsonAsync(BathroomPath, CreateSizes(1, 2));

        // Assert
        await JsonAssert.GenericResponseAsync(response, HttpStatusCode.Forbidden);
    }

    private const string BathroomPath = "/api/v1/room-types/00000000-0000-0000-0000-000000000007";

    private static object CreateSizes(long minAreaMm2, long defaultAreaMm2) => new { minAreaMm2, minWidthMm = 1600, defaultAreaMm2 };
}
