using System.Net;
using System.Text;
using System.Text.Json.Nodes;

namespace HomeVision.WebApi.Tests;

public class HouseRunTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    /// <summary>Анкета из приложения Б.</summary>
    private const string ControlHouse = """
        {
          "mode": "house",
          "site": { "widthMm": 20000, "lengthMm": 30000, "entranceSide": "south" },
          "house": { "floors": 2, "totalAreaM2": 200 },
          "residents": 7,
          "rooms": [
            { "type": "living", "desiredAreaM2": 18, "floor": 1 },
            { "type": "kitchenDining", "desiredAreaM2": 30, "floor": 1 },
            { "type": "bedroom", "desiredAreaM2": 14, "floor": 1 },
            { "type": "bathroom", "desiredAreaM2": 5, "floor": 1 },
            { "type": "hallway", "desiredAreaM2": 8, "floor": 1 },
            { "type": "storage", "desiredAreaM2": 3, "floor": 1 },
            { "type": "bedroom", "count": 3, "desiredAreaM2": 17, "floor": 2 },
            { "type": "bathroom", "desiredAreaM2": 6, "floor": 2 },
            { "type": "wardrobe", "desiredAreaM2": 6, "floor": 2 }
          ],
          "outdoor": {
            "garageSpaces": { "value": 1 },
            "canopySpaces": { "value": 1 },
            "terrace": { "required": false },
            "pool": { "widthMm": 4000, "lengthMm": 8000, "required": false },
            "garden": { "required": false }
          },
          "seed": "1"
        }
        """;

    // ПТ-23
    [Fact]
    public async Task Create_HouseWiderThanSite_ReturnsConflictAboutWidth()
    {
        // Arrange, Act
        var data = await CreateRunAsync("""
            {
              "mode": "house",
              "site": { "widthMm": 10000, "lengthMm": 30000 },
              "house": { "widthMm": 12000, "lengthMm": 15000 }
            }
            """);

        // Assert
        Assert.Equal("Conflict", data["status"]!.GetValue<string>());
        var conflict = Assert.Single(data["conflicts"]!.AsArray())!;
        Assert.Equal("house_wider_than_site", conflict["code"]!.GetValue<string>());
        Assert.Equal((14000, 10000), (conflict["requiredMm"]!.GetValue<int>(), conflict["availableMm"]!.GetValue<int>()));
        Assert.Equal(
            "Дом шириной 12 м с отступами по 1 м не помещается на участке шириной 10 м.", conflict["message"]!.GetValue<string>());
        Assert.Equal(["house.widthMm", "house.floors"], conflict["canChange"]!.AsArray().Select(x => x!.GetValue<string>()));
    }

    // ПТ-24
    [Fact]
    public async Task Create_RoomsLargerThanFloor_ReturnsConflictBeforeWalls()
    {
        // Arrange, Act
        var data = await CreateRunAsync("""
            {
              "mode": "house",
              "site": { "widthMm": 20000, "lengthMm": 30000 },
              "house": { "floors": 1, "widthMm": 10000, "lengthMm": 8000 },
              "rooms": [
                { "type": "kitchenLiving", "desiredAreaM2": 35 },
                { "type": "bedroom", "count": 2, "desiredAreaM2": 20 },
                { "type": "hallway", "desiredAreaM2": 8 }
              ]
            }
            """);

        // Assert
        Assert.Equal("Conflict", data["status"]!.GetValue<string>());
        var conflict = Assert.Single(data["conflicts"]!.AsArray())!;
        Assert.Equal((83_000_000, 80_000_000),
            (conflict["requiredMm2"]!.GetValue<long>(), conflict["availableMm2"]!.GetValue<long>()));
        Assert.Contains("83 м²", conflict["message"]!.GetValue<string>());
    }

    // ПТ-25
    [Fact]
    public async Task Create_ObjectsLargerThanSite_ReturnsConflictWithSum()
    {
        // Arrange, Act
        var data = await CreateRunAsync("""
            {
              "mode": "house",
              "site": { "widthMm": 20000, "lengthMm": 15000 },
              "house": { "widthMm": 16000, "lengthMm": 10000 },
              "outdoor": { "garageSpaces": { "value": 2 }, "pool": { "required": true } }
            }
            """);

        // Assert
        Assert.Equal("Conflict", data["status"]!.GetValue<string>());
        var conflict = Assert.Single(data["conflicts"]!.AsArray())!;
        Assert.Equal((309_000_000, 300_000_000),
            (conflict["requiredMm2"]!.GetValue<long>(), conflict["availableMm2"]!.GetValue<long>()));
        Assert.Contains("309 м²", conflict["message"]!.GetValue<string>());
    }

    // ПТ-26
    [Fact]
    public async Task Create_ControlHouse_ReturnsPlansWithSite()
    {
        // Arrange, Act
        var data = await CreateRunAsync(ControlHouse);

        // Assert
        Assert.Equal("Success", data["status"]!.GetValue<string>());
        Assert.Equal((2, 7), (data["brief"]!["house"]!["floors"]!.GetValue<int>(), data["brief"]!["house"]!["residents"]!.GetValue<int>()));
        Assert.All(data["variants"]!.AsArray(), variant =>
        {
            var plan = variant!["plan"]!;
            var floors = plan["floors"]!.AsArray();
            Assert.Equal(2, floors.Count);
            Assert.Equal(1, CountRooms(floors[0]!, "bedroom"));    // спальня родителей
            Assert.Equal(3, CountRooms(floors[1]!, "bedroom"));

            // Лестница на обоих этажах в одном месте
            var stairs = floors.Select(f => Assert.Single(f!["stairs"]!.AsArray())!).ToList();
            foreach (var field in new[] { "x", "y", "widthMm", "lengthMm" })
                Assert.Equal(stairs[0][field]!.GetValue<int>(), stairs[1][field]!.GetValue<int>());

            // Въезд начинается у южной границы и подходит к гаражу
            var site = plan["site"]!;
            var objects = site["objects"]!.AsArray().ToDictionary(o => o!["type"]!.GetValue<string>(), o => o!);
            var (driveway, garage) = (objects["driveway"], objects["garage"]);
            Assert.Equal(30_000, Bottom(driveway));
            Assert.Equal(Bottom(garage), driveway["y"]!.GetValue<int>());
            Assert.InRange(garage["x"]!.GetValue<int>(), driveway["x"]!.GetValue<int>(), Right(driveway) - 3500);
            Assert.True(objects.ContainsKey("canopy"));

            var unmet = site["unmet"]!.AsArray().Select(x => x!.GetValue<string>());
            Assert.True(objects.ContainsKey("pool") ^ unmet.Contains("pool"));
            Assert.True(objects.ContainsKey("terrace") ^ unmet.Contains("terrace"));
            Assert.True(site["gardenAreaMm2"]!.GetValue<long>() > 0);
        });
    }

    [Fact]
    public async Task GetById_HouseRun_ReturnsSavedSite()
    {
        // Arrange
        var created = await CreateRunAsync(ControlHouse);

        // Act
        var response = await factory.CreateClient().GetAsync($"/api/v1/runs/{created["id"]}");

        // Assert
        var body = await JsonAssert.GenericResponseAsync(response, HttpStatusCode.OK);
        Assert.Equal(created.ToJsonString(), body["data"]!.ToJsonString());
    }

    [Theory]
    [InlineData("""{ "mode": "house" }""", "площадь участка")]
    [InlineData("""{ "mode": "house", "site": { "areaM2": 600 }, "residents": 16 }""", "residents")]
    [InlineData("""{ "mode": "house", "site": { "areaM2": 600 }, "house": { "floors": 3 } }""", "floors")]
    [InlineData("""{ "mode": "house", "site": { "areaM2": 600 }, "outdoor": { "garageSpaces": { "value": 3 } } }""", "garageSpaces")]
    public async Task Create_InvalidHouse_ReturnsBadRequest(string json, string expected)
    {
        // Arrange, Act
        var response = await PostAsync(json);

        // Assert
        var body = await JsonAssert.GenericResponseAsync(response, HttpStatusCode.BadRequest);
        Assert.Contains(expected, Assert.Single(body["errors"]!.AsArray())!.GetValue<string>());
    }

    private static int CountRooms(JsonNode floor, string type) =>
        floor["rooms"]!.AsArray().Count(r => r!["type"]!.GetValue<string>() == type);

    private static int Right(JsonNode area) => area["x"]!.GetValue<int>() + area["widthMm"]!.GetValue<int>();

    private static int Bottom(JsonNode area) => area["y"]!.GetValue<int>() + area["lengthMm"]!.GetValue<int>();

    private Task<HttpResponseMessage> PostAsync(string json) =>
        factory.CreateClient().PostAsync("/api/v1/runs", new StringContent(json, Encoding.UTF8, "application/json"));

    private async Task<JsonNode> CreateRunAsync(string json) =>
        (await JsonAssert.GenericResponseAsync(await PostAsync(json), HttpStatusCode.OK))["data"]!;
}
