using HomeVision.Domain.Geometry;
using HomeVision.Domain.Planning;

namespace HomeVision.Domain.Tests.Planning;

/// <summary>Ожидаемые числа взяты из приложения А технического задания.</summary>
public class ControlApartmentTests
{
    // ПТ-01
    [Fact]
    public void Create_ControlApartment_Returns12Nodes16Walls5Rooms()
    {
        // Arrange, Act
        var plan = ControlApartment.Create();

        // Assert
        var floor = Assert.Single(plan.Floors);
        Assert.Equal(12, floor.Nodes.Count);
        Assert.Equal(16, floor.Walls.Count);
        Assert.Equal(5, floor.Rooms.Count);
        Assert.Equal(8, floor.Openings.Count);
        Assert.Null(plan.HouseOffset);
        Assert.Equal(PlanMode.Apartment, plan.Mode);
        Assert.Equal((1, 0, 2800), (floor.Number, floor.ElevationMm, floor.HeightMm));
    }

    // ПТ-02
    [Fact]
    public void CalculateArea_ControlApartment_Returns62195000()
    {
        // Arrange
        var floor = ControlApartment.Create().Floors[0];

        // Act
        var areas = AreaCalculator.CalculateArea(floor).Value;

        // Assert
        Assert.Equal(62_195_000, areas.RoomsMm2);
        Assert.Equal(2_805_000, areas.PartitionsMm2);
        Assert.Equal(65_000_000, areas.TotalMm2);
    }

    [Theory]
    [InlineData("Кухня-гостиная", 0, 4000, 0, 6500, 26_000_000)]
    [InlineData("Детская", 4150, 6400, 0, 4350, 9_787_500)]
    [InlineData("Спальня родителей", 6550, 10000, 0, 4350, 15_007_500)]
    [InlineData("Прихожая", 4150, 7550, 4500, 6500, 6_800_000)]
    [InlineData("Санузел", 7700, 10000, 4500, 6500, 4_600_000)]
    public void CalculateArea_ControlApartmentRoom_MatchesAppendix(
        string name, int left, int right, int top, int bottom, long expectedAreaMm2)
    {
        // Arrange
        var floor = ControlApartment.Create().Floors[0];

        // Act
        var areas = AreaCalculator.CalculateArea(floor).Value;

        // Assert
        var room = Assert.Single(areas.Rooms, r => r.Room.Name == name);
        Assert.Equal(expectedAreaMm2, room.AreaMm2);
        Assert.Equal(4, room.Contour.Points.Count);
        Assert.Equal(left, room.Contour.Points.Min(p => p.X));
        Assert.Equal(right, room.Contour.Points.Max(p => p.X));
        Assert.Equal(top, room.Contour.Points.Min(p => p.Y));
        Assert.Equal(bottom, room.Contour.Points.Max(p => p.Y));
    }

    [Theory]
    [InlineData("W1", "N1", "N2", 300)]
    [InlineData("W2", "N2", "N3", 300)]
    [InlineData("W3", "N3", "N4", 300)]
    [InlineData("W4", "N9", "N10", 300)]
    [InlineData("W5", "N10", "N11", 300)]
    [InlineData("W6", "N11", "N12", 300)]
    [InlineData("W7", "N5", "N6", 150)]
    [InlineData("W8", "N6", "N7", 150)]
    [InlineData("W9", "N7", "N8", 150)]
    [InlineData("W10", "N4", "N8", 300)]
    [InlineData("W11", "N8", "N12", 300)]
    [InlineData("W12", "N1", "N9", 300)]
    [InlineData("W13", "N2", "N5", 150)]
    [InlineData("W14", "N5", "N10", 150)]
    [InlineData("W15", "N3", "N6", 150)]
    [InlineData("W16", "N7", "N11", 150)]
    public void Create_ControlApartmentWall_MatchesAppendix(string id, string from, string to, int thicknessMm)
    {
        // Arrange, Act
        var floor = ControlApartment.Create().Floors[0];

        // Assert
        var wall = Assert.Single(floor.Walls, w => w.Id == id);
        Assert.Equal((from, to, thicknessMm, 2800), (wall.From.Id, wall.To.Id, wall.ThicknessMm, wall.HeightMm));
        Assert.Equal(thicknessMm == 300, wall.IsExternal);
    }

    [Theory]
    [InlineData("W5", OpeningType.Door, 1275, 1000, 2100, 0)]
    [InlineData("W14", OpeningType.Door, 675, 900, 2100, 0)]
    [InlineData("W7", OpeningType.Door, 825, 800, 2100, 0)]
    [InlineData("W8", OpeningType.Door, 175, 800, 2100, 0)]
    [InlineData("W16", OpeningType.Door, 775, 800, 2100, 0)]
    [InlineData("W12", OpeningType.Window, 2400, 2000, 1500, 900)]
    [InlineData("W2", OpeningType.Window, 425, 1550, 1500, 900)]
    [InlineData("W3", OpeningType.Window, 875, 1800, 1500, 900)]
    public void Create_ControlApartmentOpening_MatchesAppendix(
        string wallId, OpeningType type, int offsetMm, int widthMm, int heightMm, int sillMm)
    {
        // Arrange, Act
        var floor = ControlApartment.Create().Floors[0];

        // Assert
        var opening = Assert.Single(floor.Openings, o => o.WallId == wallId);
        Assert.Equal(new Opening(opening.Id, wallId, type, offsetMm, widthMm, heightMm, sillMm), opening);
    }
}
