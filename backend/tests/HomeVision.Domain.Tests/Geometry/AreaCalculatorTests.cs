using HomeVision.Domain.Geometry;
using HomeVision.Domain.Planning;
using static HomeVision.Domain.Tests.TestPlans;

namespace HomeVision.Domain.Tests.Geometry;

public class AreaCalculatorTests
{
    [Fact]
    public void CalculateArea_SingleRoom_ReturnsInnerContour()
    {
        // Arrange
        var floor = CreateRectangle(4000, 3000);
        floor.AddRoom(new Room("R1", "Комната", new Point(2000, 1500)));

        // Act
        var areas = AreaCalculator.CalculateArea(floor).Value;

        // Assert
        Assert.Equal(12_000_000, areas.RoomsMm2);
        Assert.Equal(12_000_000, areas.TotalMm2);
        Assert.Equal([new(0, 0), new(4000, 0), new(4000, 3000), new(0, 3000)], areas.Rooms[0].Contour.Points);
    }

    // ПТ-03: чистая длина перегородки 4 м
    [Fact]
    public void CalculateArea_PartitionMovedByHalfMeter_MovesTwoSquareMeters()
    {
        // Arrange
        var before = CreateTwoRooms(partitionX: 5000);
        var after = CreateTwoRooms(partitionX: 5500);

        // Act
        var areasBefore = AreaCalculator.CalculateArea(before).Value;
        var areasAfter = AreaCalculator.CalculateArea(after).Value;

        // Assert
        Assert.Equal(2_000_000, areasAfter.Rooms[0].AreaMm2 - areasBefore.Rooms[0].AreaMm2);
        Assert.Equal(-2_000_000, areasAfter.Rooms[1].AreaMm2 - areasBefore.Rooms[1].AreaMm2);
        Assert.Equal(areasBefore.RoomsMm2, areasAfter.RoomsMm2);
        Assert.Equal(areasBefore.TotalMm2, areasAfter.TotalMm2);
    }

    [Fact]
    public void CalculateArea_CrossingPartitions_ReturnsFourRooms()
    {
        // Arrange
        var floor = CreateRectangle(4150, 4150);
        Assert.True(floor.AddWall(CreateWall("P1", 2075, -150, 2075, 4300)).IsValid);
        Assert.True(floor.AddWall(CreateWall("P2", -150, 2075, 4300, 2075)).IsValid);
        floor.AddRoom(new Room("R1", "1", new Point(1000, 1000)));
        floor.AddRoom(new Room("R2", "2", new Point(3000, 1000)));
        floor.AddRoom(new Room("R3", "3", new Point(1000, 3000)));
        floor.AddRoom(new Room("R4", "4", new Point(3000, 3000)));

        // Act
        var areas = AreaCalculator.CalculateArea(floor).Value;

        // Assert
        Assert.All(areas.Rooms, r => Assert.Equal(4_000_000, r.AreaMm2));
        // Две перегородки 4150 × 150, квадрат их пересечения считается один раз
        Assert.Equal(2 * 4150 * 150 - 150 * 150, areas.PartitionsMm2);
    }

    [Fact]
    public void CalculateArea_WallsOfDifferentThickness_UsesHalfOfEachWall()
    {
        // Arrange: правая половина верхней стены тоньше на 100 мм, грань отступает на 50 мм
        var floor = CreateFloor(
            CreateWall("W1", -150, -150, 2000, -150, 300),
            CreateWall("W2", 2000, -150, 4150, -150, 200),
            CreateWall("W3", 4150, -150, 4150, 3150, 300),
            CreateWall("W4", 4150, 3150, -150, 3150, 300),
            CreateWall("W5", -150, 3150, -150, -150, 300));
        floor.AddRoom(new Room("R1", "Комната", new Point(2000, 1500)));

        // Act
        var areas = AreaCalculator.CalculateArea(floor).Value;

        // Assert
        Assert.Equal(4000 * 3000 + 2000 * 50, areas.RoomsMm2);
        Assert.Equal(areas.TotalMm2, areas.RoomsMm2);
    }

    [Fact]
    public void CalculateArea_PartitionWithFreeEnd_SubtractsItsArea()
    {
        // Arrange
        var floor = CreateRectangle(4000, 3000);
        Assert.True(floor.AddWall(CreateWall("W5", 2000, -150, 2000, 1000)).IsValid);
        floor.AddRoom(new Room("R1", "Комната", new Point(1000, 2000)));

        // Act
        var areas = AreaCalculator.CalculateArea(floor).Value;

        // Assert
        Assert.Equal(12_000_000 - 1000 * 150, areas.RoomsMm2);
        Assert.Equal(1000 * 150, areas.PartitionsMm2);
    }

    [Fact]
    public void CalculateArea_WithOpenings_DoesNotChangeAreas()
    {
        // Arrange
        var floor = CreateTwoRooms(partitionX: 5000);
        var before = AreaCalculator.CalculateArea(floor).Value;
        var partition = floor.Walls.Single(w => w.Id == "W5");
        Assert.True(floor.AddOpening(CreateDoor("D1", partition.Id, offsetMm: 1000)).IsValid);

        // Act
        var after = AreaCalculator.CalculateArea(floor).Value;

        // Assert
        Assert.Equal(before.RoomsMm2, after.RoomsMm2);
        Assert.Equal(before.PartitionsMm2, after.PartitionsMm2);
    }

    [Fact]
    public void CalculateArea_RegionWithoutRoom_ReturnsError()
    {
        // Arrange
        var floor = CreateRectangle(4000, 3000);

        // Act
        var result = AreaCalculator.CalculateArea(floor);

        // Assert
        Assert.Equal("Г-15", result.Violation?.Code);
    }

    [Fact]
    public void CalculateArea_TwoRoomsInOneRegion_ReturnsError()
    {
        // Arrange
        var floor = CreateRectangle(4000, 3000);
        floor.AddRoom(new Room("R1", "Кухня", new Point(1000, 1500)));
        floor.AddRoom(new Room("R2", "Спальня", new Point(3000, 1500)));

        // Act
        var result = AreaCalculator.CalculateArea(floor);

        // Assert
        Assert.Equal("Г-15", result.Violation?.Code);
    }

    [Theory]
    [InlineData(9000, 1500)]    // снаружи
    [InlineData(-100, 1500)]    // в толще наружной стены
    public void CalculateArea_AnchorOutsideRegions_ReturnsError(int x, int y)
    {
        // Arrange
        var floor = CreateRectangle(4000, 3000);
        floor.AddRoom(new Room("R1", "Кухня", new Point(2000, 1500)));
        floor.AddRoom(new Room("R2", "Спальня", new Point(x, y)));

        // Act
        var result = AreaCalculator.CalculateArea(floor);

        // Assert
        Assert.Equal("Г-15", result.Violation?.Code);
    }

    [Fact]
    public void CalculateArea_NoWalls_ReturnsError()
    {
        // Arrange
        var floor = new Floor(1);

        // Act
        var result = AreaCalculator.CalculateArea(floor);

        // Assert
        Assert.Equal("Г-14", result.Violation?.Code);
    }

    [Fact]
    public void CalculateArea_OpenContour_ReturnsError()
    {
        // Arrange
        var floor = CreateFloor(
            CreateWall("W1", 0, 0, 4000, 0),
            CreateWall("W2", 4000, 0, 4000, 3000),
            CreateWall("W3", 4000, 3000, 0, 3000));

        // Act
        var result = AreaCalculator.CalculateArea(floor);

        // Assert
        Assert.Equal("Г-14", result.Violation?.Code);
    }

    [Fact]
    public void CalculateArea_WallOutsideRooms_ReturnsError()
    {
        // Arrange
        var floor = CreateRectangle(4000, 3000);
        Assert.True(floor.AddWall(CreateWall("W5", 4150, 1500, 6000, 1500)).IsValid);
        floor.AddRoom(new Room("R1", "Комната", new Point(2000, 1500)));

        // Act
        var result = AreaCalculator.CalculateArea(floor);

        // Assert
        Assert.Equal("Г-14", result.Violation?.Code);
    }

    [Fact]
    public void CalculateArea_WallsNotConnected_ReturnsError()
    {
        // Arrange: замкнутый контур посреди комнаты
        var floor = CreateRectangle(6000, 6000);
        Assert.True(floor.AddWall(CreateWall("W5", 2000, 2000, 4000, 2000)).IsValid);
        Assert.True(floor.AddWall(CreateWall("W6", 4000, 2000, 4000, 4000)).IsValid);
        Assert.True(floor.AddWall(CreateWall("W7", 4000, 4000, 2000, 4000)).IsValid);
        Assert.True(floor.AddWall(CreateWall("W8", 2000, 4000, 2000, 2000)).IsValid);
        floor.AddRoom(new Room("R1", "Внешняя", new Point(1000, 1000)));
        floor.AddRoom(new Room("R2", "Внутренняя", new Point(3000, 3000)));

        // Act
        var result = AreaCalculator.CalculateArea(floor);

        // Assert
        Assert.Equal("Г-14", result.Violation?.Code);
    }

    /// <summary>Прямоугольник 10 × 4 м, разделённый вертикальной перегородкой.</summary>
    private static Floor CreateTwoRooms(int partitionX)
    {
        var floor = CreateRectangle(10_000, 4000);
        Assert.True(floor.AddWall(CreateWall("W5", partitionX, -150, partitionX, 4150)).IsValid);
        floor.AddRoom(new Room("R1", "Левая", new Point(1000, 2000)));
        floor.AddRoom(new Room("R2", "Правая", new Point(9000, 2000)));
        return floor;
    }
}
