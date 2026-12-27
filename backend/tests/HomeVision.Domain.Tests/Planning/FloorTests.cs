using HomeVision.Domain.Planning;
using static HomeVision.Domain.Tests.TestPlans;

namespace HomeVision.Domain.Tests.Planning;

public class FloorTests
{
    [Fact]
    public void AddWall_NodeWithSameCoordinates_MergesNodes()
    {
        // Arrange
        var floor = CreateFloor(CreateWall("W1", 0, 0, 4000, 0));
        var duplicate = new Node("N99", 4000, 0);
        var wall = Wall.Create("W2", duplicate, new Node("N3", 4000, 3000), 150, 2800).Value;

        // Act
        var result = floor.AddWall(wall);

        // Assert
        Assert.True(result.IsValid);
        Assert.Equal(3, floor.Nodes.Count);
        Assert.Equal("4000;0", floor.Walls[1].From.Id);
    }

    [Fact]
    public void AddWall_NodeIdTakenByOtherPoint_ReturnsError()
    {
        // Arrange
        var floor = CreateFloor(CreateWall("W1", 0, 0, 4000, 0));
        var wall = Wall.Create("W2", new Node("0;0", 0, 5000), new Node("N3", 4000, 5000), 150, 2800).Value;

        // Act
        var result = floor.AddWall(wall);

        // Assert
        Assert.False(result.IsValid);
        Assert.Single(floor.Walls);
    }

    [Fact]
    public void AddWall_DuplicateId_ReturnsError()
    {
        // Arrange
        var floor = CreateFloor(CreateWall("W1", 0, 0, 4000, 0));

        // Act
        var result = floor.AddWall(CreateWall("W1", 0, 5000, 4000, 5000));

        // Assert
        Assert.False(result.IsValid);
        Assert.Single(floor.Walls);
    }

    [Theory]
    [InlineData(0, 0, 4000, 0)]        // та же стена
    [InlineData(4000, 0, 0, 0)]        // та же стена в обратную сторону
    [InlineData(3000, 0, 6000, 0)]     // частичное наложение
    [InlineData(1000, 0, 2000, 0)]     // внутри существующей
    [InlineData(0, 149, 4000, 149)]    // оси рядом, стены перекрываются толщиной
    public void AddWall_OverlapsExisting_ReturnsError(int x1, int y1, int x2, int y2)
    {
        // Arrange
        var floor = CreateFloor(CreateWall("W1", 0, 0, 4000, 0));

        // Act
        var result = floor.AddWall(CreateWall("W2", x1, y1, x2, y2));

        // Assert
        Assert.Equal("Г-10", result.Violation?.Code);
        Assert.Single(floor.Walls);
    }

    [Theory]
    [InlineData(4000, 0, 6000, 0)]     // продолжение по той же оси
    [InlineData(0, 150, 4000, 150)]    // стены касаются гранями
    public void AddWall_TouchesExisting_IsAccepted(int x1, int y1, int x2, int y2)
    {
        // Arrange
        var floor = CreateFloor(CreateWall("W1", 0, 0, 4000, 0));

        // Act
        var result = floor.AddWall(CreateWall("W2", x1, y1, x2, y2));

        // Assert
        Assert.True(result.IsValid);
        Assert.Equal(2, floor.Walls.Count);
    }

    [Fact]
    public void AddWall_CrossesExisting_SplitsBothWalls()
    {
        // Arrange
        var floor = CreateFloor(CreateWall("W1", 0, 0, 4000, 0));

        // Act
        var result = floor.AddWall(CreateWall("W2", 1000, -2000, 1000, 2000));

        // Assert
        Assert.True(result.IsValid);
        Assert.Equal(2, result.Value.Count);
        Assert.Equal(4, floor.Walls.Count);
        Assert.Equal(5, floor.Nodes.Count);
        Assert.Equal(4, CountWallsAt(floor, new Point(1000, 0)));
    }

    [Fact]
    public void AddWall_CrossesSeveralWallsBackwards_OrdersSegmentsAlongWall()
    {
        // Arrange
        var floor = CreateFloor(
            CreateWall("W1", 1000, -1000, 1000, 1000),
            CreateWall("W2", 3000, -1000, 3000, 1000));

        // Act
        var result = floor.AddWall(CreateWall("W3", 4000, 0, 0, 0));

        // Assert
        Assert.Equal([4000, 3000, 1000], result.Value.Select(w => w.From.X));
        Assert.Equal([3000, 1000, 0], result.Value.Select(w => w.To.X));
        Assert.Equal(7, floor.Walls.Select(w => w.Id).Distinct().Count());
    }

    // ПТ-04, первая часть
    [Fact]
    public void AddWall_JoinsMiddleOfExisting_CreatesThreeSegmentsAtNode()
    {
        // Arrange
        var floor = CreateFloor(CreateWall("W1", 0, 0, 4000, 0));

        // Act
        var result = floor.AddWall(CreateWall("W2", 2000, 0, 2000, 3000));

        // Assert
        Assert.True(result.IsValid);
        Assert.Equal(3, floor.Walls.Count);
        Assert.Equal(3, CountWallsAt(floor, new Point(2000, 0)));
    }

    // ПТ-04, вторая часть
    [Fact]
    public void AddWall_JoinsAtDoor_ReturnsErrorAndKeepsFloor()
    {
        // Arrange
        var floor = CreateFloor(CreateWall("W1", 0, 0, 4000, 0));
        Assert.True(floor.AddOpening(CreateDoor("D1", "W1", offsetMm: 1600)).IsValid);
        var wallsBefore = floor.Walls.ToList();
        var openingsBefore = floor.Openings.ToList();
        var nodesBefore = floor.Nodes.ToList();

        // Act
        var result = floor.AddWall(CreateWall("W2", 2000, 0, 2000, 3000));

        // Assert
        Assert.Equal("Г-13", result.Violation?.Code);
        Assert.Equal(wallsBefore, floor.Walls);
        Assert.Equal(openingsBefore, floor.Openings);
        Assert.Equal(nodesBefore, floor.Nodes);
    }

    [Theory]
    [InlineData(2074, "Г-11")]    // половина толщины 75 мм: стена задевает дверь на 1 мм
    [InlineData(2075, null)]
    public void AddWall_JoinsNextToDoor_ChecksWallThickness(int doorOffsetMm, string? expectedCode)
    {
        // Arrange
        var floor = CreateFloor(CreateWall("W1", 0, 0, 4000, 0));
        Assert.True(floor.AddOpening(CreateDoor("D1", "W1", doorOffsetMm)).IsValid);

        // Act
        var result = floor.AddWall(CreateWall("W2", 2000, 0, 2000, 3000));

        // Assert
        Assert.Equal(expectedCode, result.Violation?.Code);
    }

    [Theory]
    [InlineData(0, 4000, 500, 500)]       // дверь до точки деления
    [InlineData(0, 4000, 2500, 500)]      // дверь после точки деления
    [InlineData(4000, 0, 2500, 500)]      // стена направлена справа налево
    public void AddWall_SplitsWallWithDoor_KeepsDoorPosition(int fromX, int toX, int offsetMm, int expectedOffsetMm)
    {
        // Arrange
        var floor = CreateFloor(CreateWall("W1", fromX, 0, toX, 0));
        Assert.True(floor.AddOpening(CreateDoor("D1", "W1", offsetMm)).IsValid);
        var positionBefore = DoorStartX(floor);

        // Act
        var result = floor.AddWall(CreateWall("W2", 2000, 0, 2000, 3000));

        // Assert
        Assert.True(result.IsValid);
        Assert.Equal(expectedOffsetMm, floor.Openings[0].OffsetMm);
        Assert.Equal(positionBefore, DoorStartX(floor));
    }

    [Theory]
    [InlineData(-1, 800)]              // до начала стены
    [InlineData(3201, 800)]            // за концом стены
    [InlineData(int.MaxValue, 800)]    // сумма отступа и ширины не помещается в int
    [InlineData(1000, 0)]              // нулевая ширина
    public void AddOpening_OutsideWall_ReturnsError(int offsetMm, int widthMm)
    {
        // Arrange
        var floor = CreateFloor(CreateWall("W1", 0, 0, 4000, 0));

        // Act
        var result = floor.AddOpening(CreateDoor("D1", "W1", offsetMm, widthMm));

        // Assert
        Assert.Equal("Г-11", result.Violation?.Code);
        Assert.Empty(floor.Openings);
    }

    [Theory]
    [InlineData(74, false)]
    [InlineData(75, true)]
    [InlineData(3125, true)]
    [InlineData(3126, false)]
    public void AddOpening_NearAdjoiningWalls_ChecksTheirThickness(int offsetMm, bool expected)
    {
        // Arrange
        var floor = CreateFloor(
            CreateWall("W1", 0, 0, 4000, 0),
            CreateWall("W2", 0, 0, 0, 3000),
            CreateWall("W3", 4000, 0, 4000, 3000));

        // Act
        var result = floor.AddOpening(CreateDoor("D1", "W1", offsetMm));

        // Assert
        Assert.Equal(expected, result.IsValid);
    }

    [Fact]
    public void AddOpening_UnknownWall_ReturnsError()
    {
        // Arrange
        var floor = CreateFloor(CreateWall("W1", 0, 0, 4000, 0));

        // Act
        var result = floor.AddOpening(CreateDoor("D1", "W2", offsetMm: 1000));

        // Assert
        Assert.Equal("Г-11", result.Violation?.Code);
    }

    [Theory]
    [InlineData(1799, false)]
    [InlineData(1800, true)]
    public void AddOpening_NextToAnotherOpening_RejectsOnlyIntersection(int offsetMm, bool expected)
    {
        // Arrange
        var floor = CreateFloor(CreateWall("W1", 0, 0, 4000, 0));
        Assert.True(floor.AddOpening(CreateDoor("D1", "W1", offsetMm: 1000)).IsValid);

        // Act
        var result = floor.AddOpening(CreateDoor("D2", "W1", offsetMm));

        // Assert
        Assert.Equal(expected, result.IsValid);
        Assert.Equal(expected ? null : "Г-12", result.Violation?.Code);
    }

    [Theory]
    [InlineData(900, 1900, true)]      // верх ровно на высоте стены
    [InlineData(900, 1901, false)]
    [InlineData(-1, 1500, false)]
    [InlineData(900, 0, false)]
    public void AddOpening_VerticalSize_MustFitWallHeight(int sillMm, int heightMm, bool expected)
    {
        // Arrange
        var floor = CreateFloor(CreateWall("W1", 0, 0, 4000, 0));

        // Act
        var result = floor.AddOpening(new Opening("O1", "W1", OpeningType.Window, 1000, 1000, heightMm, sillMm));

        // Assert
        Assert.Equal(expected, result.IsValid);
        Assert.Equal(expected ? null : "Г-12", result.Violation?.Code);
    }

    [Fact]
    public void AddOpening_DuplicateId_ReturnsError()
    {
        // Arrange
        var floor = CreateFloor(CreateWall("W1", 0, 0, 4000, 0));
        Assert.True(floor.AddOpening(CreateDoor("D1", "W1", offsetMm: 500)).IsValid);

        // Act
        var result = floor.AddOpening(CreateDoor("D1", "W1", offsetMm: 2000));

        // Assert
        Assert.False(result.IsValid);
        Assert.Single(floor.Openings);
    }

    [Fact]
    public void AddRoom_DuplicateId_ReturnsError()
    {
        // Arrange
        var floor = new Floor(1);
        Assert.True(floor.AddRoom(new Room("R1", "Кухня", new Point(0, 0))).IsValid);

        // Act
        var result = floor.AddRoom(new Room("R1", "Спальня", new Point(5000, 0)));

        // Assert
        Assert.False(result.IsValid);
        Assert.Single(floor.Rooms);
    }

    private static int CountWallsAt(Floor floor, Point point) =>
        floor.Walls.Count(w => w.From.Position == point || w.To.Position == point);

    private static int DoorStartX(Floor floor)
    {
        var door = floor.Openings.Single();
        var wall = floor.Walls.Single(w => w.Id == door.WallId);
        return wall.From.X + Math.Sign(wall.To.X - wall.From.X) * door.OffsetMm;
    }
}
