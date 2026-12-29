using HomeVision.Domain.Geometry;
using HomeVision.Domain.Planning;

namespace HomeVision.Domain.Tests.Planning;

public class PlanScoreTests
{
    [Fact]
    public void Create_ControlApartment_ReturnsPointsForEachPart()
    {
        // Arrange
        var plan = ControlApartment.Create();

        // Act
        var score = PlanScore.Create(plan);

        // Assert: санузел далеко от кухни, поэтому за трубы баллов нет. Спальни выходят на север, гостиная — на запад
        Assert.Equal(new PlanScore(Doors: 25, Light: 5, Sun: 0, Proportions: 13, Pipes: 0, Areas: 19, Corridors: 9), score);
        Assert.Equal(71, score.Total);
    }

    [Theory]
    [InlineData("hallway", 25)]
    [InlineData("hall", 25)]
    [InlineData("kitchenLiving", 5)]    // остались только баллы за санузел: в плане его нет
    public void Create_BedroomDoor_DependsOnRoomBehindIt(string nextRoom, int expected)
    {
        // Arrange
        var floor = CreateTwoRooms(1, "bedroom", nextRoom);
        Assert.Null(floor.AddOpening(TestPlans.CreateDoor("D1", "W5", 1_000)).Violation);

        // Act
        var score = PlanScore.Create(CreatePlan(floor));

        // Assert
        Assert.Equal(expected, score.Doors);
    }

    [Theory]
    [InlineData("hallway", 25)]
    [InlineData("kitchen", 20)]
    public void Create_BathroomDoor_DependsOnRoomBehindIt(string nextRoom, int expected)
    {
        // Arrange
        var floor = CreateTwoRooms(1, "bathroom", nextRoom);
        Assert.Null(floor.AddOpening(TestPlans.CreateDoor("D1", "W5", 1_000)).Violation);

        // Act
        var score = PlanScore.Create(CreatePlan(floor));

        // Assert
        Assert.Equal(expected, score.Doors);
    }

    // Спальня 4 × 4 м: до 1/8 пола не хватает одного окна 1 × 1 м, двух достаточно
    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 3)]
    [InlineData(2, 5)]
    [InlineData(3, 5)]
    public void Create_BedroomWindows_CountsTheirTotalArea(int windows, int expected)
    {
        // Arrange
        var floor = CreateOneRoom(4_000, 4_000);
        for (var i = 1; i <= windows; i++)
        {
            Assert.Null(floor.AddOpening(new Opening(
                $"O{i}", "W1", OpeningType.Window, OffsetMm: i * 1_100 - 700, WidthMm: 1_000, HeightMm: 1_000, SillMm: 900)).Violation);
        }

        // Act
        var score = PlanScore.Create(CreatePlan(floor));

        // Assert
        Assert.Equal(expected, score.Light);
    }

    // Север сверху: W1 — северная стена, W2 — восточная, W3 — южная, W4 — западная
    [Theory]
    [InlineData("bedroom", "W2", 10)]
    [InlineData("children", "W2", 10)]
    [InlineData("bedroom", "W3", 0)]
    [InlineData("bedroom", "W1", 0)]
    [InlineData("living", "W3", 10)]
    [InlineData("kitchenLiving", "W3", 10)]
    [InlineData("living", "W4", 0)]
    [InlineData("kitchen", "W1", 10)]    // для кухни сторона не важна, оценивать нечего
    public void Create_WindowSide_DependsOnRoomType(string type, string wallId, int expected)
    {
        // Arrange
        var floor = CreateOneRoom(4_000, 4_000, type);
        AddWindow(floor, "O1", wallId);

        // Act
        var score = PlanScore.Create(CreatePlan(floor));

        // Assert
        Assert.Equal(expected, score.Sun);
    }

    [Fact]
    public void Create_WindowsOnTwoSides_OneGoodSideIsEnough()
    {
        // Arrange
        var floor = CreateOneRoom(4_000, 4_000);
        AddWindow(floor, "O1", "W1");
        AddWindow(floor, "O2", "W2");

        // Act
        var score = PlanScore.Create(CreatePlan(floor));

        // Assert
        Assert.Equal(10, score.Sun);
    }

    // В тестовом доме нет окон, поэтому гостиная и спальня баллов не дают, а терраса даёт треть
    [Theory]
    [InlineData(2_000, 11_600, 3)]
    [InlineData(2_000, 3_000, 0)]
    [InlineData(9_600, 6_000, 0)]
    public void Create_Terrace_CountsOnlySouthOfHouse(int x, int y, int expected)
    {
        // Arrange: дом занимает на участке от 5 до 11,6 м с севера на юг
        var plan = TestHouse.WithObjects(new SiteObject(SiteObjectType.Terrace, new Area(x, y, 3_000, 2_000)));

        // Act
        var score = PlanScore.Create(plan);

        // Assert
        Assert.Equal(expected, score.Sun);
    }

    [Theory]
    [InlineData(4_000, 4_000, 15)]
    [InlineData(6_000, 4_000, 15)]
    [InlineData(4_000, 8_000, 8)]
    [InlineData(10_000, 4_000, 0)]
    [InlineData(12_000, 4_000, 0)]
    public void Create_RoomSides_LongRoomLosesPoints(int widthMm, int lengthMm, int expected)
    {
        // Arrange
        var plan = CreatePlan(CreateOneRoom(widthMm, lengthMm));

        // Act
        var score = PlanScore.Create(plan);

        // Assert
        Assert.Equal(expected, score.Proportions);
    }

    [Theory]
    [InlineData("kitchen", 15)]
    [InlineData("kitchenLiving", 15)]
    [InlineData("bathroom", 15)]
    [InlineData("toilet", 15)]
    [InlineData("bedroom", 0)]
    public void Create_BathroomOnFirstFloor_NeedsKitchenOrBathroomNearby(string nextRoom, int expected)
    {
        // Arrange
        var plan = CreatePlan(CreateTwoRooms(1, "bathroom", nextRoom));

        // Act
        var score = PlanScore.Create(plan);

        // Assert
        Assert.Equal(expected, score.Pipes);
    }

    [Theory]
    [InlineData("bathroom", 15)]
    [InlineData("toilet", 15)]
    [InlineData("storage", 8)]
    [InlineData("kitchen", 8)]
    [InlineData("living", 0)]
    [InlineData("bedroom", 0)]
    public void Create_BathroomOnSecondFloor_DependsOnRoomBelow(string roomBelow, int expected)
    {
        // Arrange
        var plan = CreatePlan(CreateTwoRooms(1, roomBelow, "kitchen"), CreateTwoRooms(2, "bathroom", "bedroom"));

        // Act
        var score = PlanScore.Create(plan);

        // Assert
        Assert.Equal(expected, score.Pipes);
    }

    [Theory]
    [InlineData("kitchen", 15)]
    [InlineData("bedroom", 0)]
    public void Create_Toilet_NeedsPipesLikeBathroom(string nextRoom, int expected)
    {
        // Arrange
        var plan = CreatePlan(CreateTwoRooms(1, "toilet", nextRoom));

        // Act
        var score = PlanScore.Create(plan);

        // Assert
        Assert.Equal(expected, score.Pipes);
    }

    // Внутри 10,15 м, из них 0,15 м занимает перегородка: прихожая — 10, 15 и 20 % площади комнат
    [Theory]
    [InlineData(1_075, 10)]
    [InlineData(1_575, 5)]
    [InlineData(2_075, 0)]
    [InlineData(4_075, 0)]
    public void Create_HallwayArea_LargeHallwayLosesPoints(int partitionX, int expected)
    {
        // Arrange
        var plan = CreatePlan(CreateTwoRooms(1, "hallway", "living", partitionX));

        // Act
        var score = PlanScore.Create(plan);

        // Assert
        Assert.Equal(expected, score.Corridors);
    }

    [Fact]
    public void Create_RoomsWithoutDesiredArea_ReturnsFullPointsForAreas()
    {
        // Arrange: в тестовом доме желаемые площади не заданы, делить на ноль нельзя
        var plan = TestHouse.Create();

        // Act
        var score = PlanScore.Create(plan);

        // Assert
        Assert.Equal(20, score.Areas);
    }

    private static Plan CreatePlan(params Floor[] floors) => new(PlanMode.House, floors);

    private static Floor CreateOneRoom(int widthMm, int lengthMm, string type = "bedroom")
    {
        var floor = TestPlans.CreateRectangle(widthMm, lengthMm);
        Assert.Null(floor.AddRoom(TestPlans.CreateRoom("R1", "Комната", 1_000, 1_000) with { Type = type }).Violation);
        return floor;
    }

    private static void AddWindow(Floor floor, string id, string wallId) => Assert.Null(floor.AddOpening(new Opening(
        id, wallId, OpeningType.Window, OffsetMm: 1_000, WidthMm: 1_800, HeightMm: 1_500, SillMm: 900)).Violation);

    /// <summary>Две комнаты в прямоугольнике 10,15 × 4 м, между ними перегородка W5.</summary>
    private static Floor CreateTwoRooms(int number, string leftType, string rightType, int partitionX = 5_075)
    {
        var floor = new Floor(number, (number - 1) * 3_100, 2_800);
        foreach (var wall in TestPlans.CreateRectangle(10_150, 4_000).Walls)
            Assert.Null(floor.AddWall(wall).Violation);
        Assert.Null(floor.AddWall(TestPlans.CreateWall("W5", partitionX, -150, partitionX, 4_150)).Violation);
        Assert.Null(floor.AddRoom(TestPlans.CreateRoom("R1", leftType, 500, 500) with { Type = leftType }).Violation);
        Assert.Null(floor.AddRoom(TestPlans.CreateRoom("R2", rightType, 9_500, 500) with { Type = rightType }).Violation);
        return floor;
    }
}
