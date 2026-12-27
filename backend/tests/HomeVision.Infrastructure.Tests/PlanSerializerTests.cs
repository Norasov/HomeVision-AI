using System.Text.Json.Nodes;
using HomeVision.Domain.Geometry;
using HomeVision.Domain.Planning;
using HomeVision.Infrastructure.Data;

namespace HomeVision.Infrastructure.Tests;

public class PlanSerializerTests
{
    [Fact]
    public void Deserialize_SerializedControlApartment_RestoresPlan()
    {
        // Arrange
        var expected = ControlApartment.Create();

        // Act
        var actual = PlanSerializer.Deserialize(PlanSerializer.Serialize(expected));

        // Assert
        PlanAssert.Equal(expected, actual);
        Assert.Equal(62_195_000, AreaCalculator.CalculateArea(actual.Floors[0]).Value.RoomsMm2);
    }

    [Fact]
    public void Deserialize_HouseWithOffsetAndTwoFloors_RestoresThem()
    {
        // Arrange
        var expected = new Plan(
            PlanMode.House, [new Floor(1, 0, 2800), new Floor(2, 3000, 2700)], new Point(1300, 12300));

        // Act
        var actual = PlanSerializer.Deserialize(PlanSerializer.Serialize(expected));

        // Assert
        PlanAssert.Equal(expected, actual);
    }

    [Fact]
    public void Serialize_ControlApartment_DoesNotStoreCalculatedAreas()
    {
        // Arrange
        var plan = ControlApartment.Create();

        // Act
        var json = JsonNode.Parse(PlanSerializer.Serialize(plan))!;

        // Assert
        var room = json["floors"]![0]!["rooms"]![0]!.AsObject();
        Assert.Equal(["id", "type", "name", "desiredAreaMm2", "anchor"], room.Select(p => p.Key));
        Assert.Equal("apartment", json["mode"]!.GetValue<string>());
    }
}
