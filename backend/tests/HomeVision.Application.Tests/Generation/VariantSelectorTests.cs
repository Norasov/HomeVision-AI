using HomeVision.Application.Generation;
using HomeVision.Domain.Geometry;
using HomeVision.Domain.Planning;

namespace HomeVision.Application.Tests.Generation;

public class VariantSelectorTests
{
    // Раздел 7.5: одинаковые соседства и сдвиг центров меньше 1000 мм — почти один и тот же план
    [Theory]
    [InlineData(5000, 1)]
    [InlineData(6900, 1)]    // центры сдвинуты на 950 мм
    [InlineData(7100, 2)]    // центры сдвинуты на 1050 мм
    public void Select_TwoPlansWithSameNeighbors_DependsOnCenterShift(int secondWallX, int expected)
    {
        // Arrange
        Plan[] plans = [CreateTwoRooms(5000, "bedroom", "bathroom"), CreateTwoRooms(secondWallX, "bedroom", "bathroom")];

        // Act
        var selected = VariantSelector.Select(plans, new GenerationSettings());

        // Assert
        Assert.Equal(expected, selected.Count);
    }

    [Fact]
    public void Select_SameTypeRoomsSwapped_AreOnePlan()
    {
        // Arrange: у двух спален поменялись только номера
        Plan[] plans = [CreateTwoRooms(5000, "bedroom", "bedroom", "R1", "R2"), CreateTwoRooms(5000, "bedroom", "bedroom", "R2", "R1")];

        // Act
        var selected = VariantSelector.Select(plans, new GenerationSettings());

        // Assert
        Assert.Single(selected);
    }

    [Fact]
    public void Select_ManyDifferentPlans_ReturnsNoMoreThanLimit()
    {
        // Arrange: проверяется только число вариантов, поэтому разница в баллах не ограничена
        var plans = Enumerable.Range(1, 5).Select(i => CreateTwoRooms(i * 3000, "bedroom", "bathroom"));

        // Act
        var selected = VariantSelector.Select(plans, new GenerationSettings { MaxScoreGap = 100 });

        // Assert
        Assert.Equal(3, selected.Count);
    }

    [Fact]
    public void Select_BedroomAndBathroomAreas_PrefersDesiredProportions()
    {
        // Arrange: желаемые площади равны, поэтому лучше план с перегородкой посередине
        Plan[] plans = [CreateTwoRooms(3000, "bedroom", "bathroom"), CreateTwoRooms(9000, "bedroom", "bathroom")];

        // Act
        var selected = VariantSelector.Select(plans, new GenerationSettings());

        // Assert
        Assert.Equal(AreaOfFirstRoom(plans[1]), AreaOfFirstRoom(selected[0]));
    }

    [Fact]
    public void Select_BedroomOpensToHallway_GoesBeforePlanWithBetterAreas()
    {
        // Arrange: у первого плана площади точнее, но из прихожей нет двери в спальню
        Plan[] plans = [CreateTwoRooms(9000, "bedroom", "hallway"), CreateTwoRooms(7100, "bedroom", "hallway", hasDoor: true)];

        // Act
        var selected = VariantSelector.Select(plans, new GenerationSettings());

        // Assert
        Assert.Same(plans[1], selected[0]);
    }

    [Fact]
    public void Select_PlanMuchWorseThanBest_IsNotReturned()
    {
        // Arrange: без двери план теряет 20 баллов, а допустимая разница — 15
        Plan[] plans = [CreateTwoRooms(7100, "bedroom", "hallway", hasDoor: true), CreateTwoRooms(5000, "bedroom", "hallway")];

        // Act
        var selected = VariantSelector.Select(plans, new GenerationSettings());

        // Assert
        Assert.Same(plans[0], Assert.Single(selected));
    }

    [Fact]
    public void Select_RoomsTouchByCorner_AreNotNeighbors()
    {
        // Arrange: нижняя перегородка чуть левее или чуть правее верхней, общая стена по диагонали 200 мм
        Plan[] plans = [CreateFourRooms(8800), CreateFourRooms(9200)];

        // Act
        var selected = VariantSelector.Select(plans, new GenerationSettings());

        // Assert
        Assert.Single(selected);
    }

    private static long AreaOfFirstRoom(Plan plan) =>
        AreaCalculator.CalculateArea(plan.Floors[0]).Value.Rooms[0].AreaMm2;

    /// <summary>Две комнаты в прямоугольнике 18 × 4 м, wallX — положение перегородки.</summary>
    private static Plan CreateTwoRooms(
        int wallX, string leftType, string rightType, string leftId = "R1", string rightId = "R2", bool hasDoor = false)
    {
        var floor = new Floor(1, 0, 2800);
        AddWall(floor, "W1", -150, -150, 18_150, -150, 300);
        AddWall(floor, "W2", 18_150, -150, 18_150, 4150, 300);
        AddWall(floor, "W3", 18_150, 4150, -150, 4150, 300);
        AddWall(floor, "W4", -150, 4150, -150, -150, 300);
        AddWall(floor, "W5", wallX, -150, wallX, 4150, 150);
        Assert.Null(floor.AddRoom(new Room(leftId, leftType, leftType, 1_000_000, new Point(wallX / 2, 2000))).Violation);
        Assert.Null(floor.AddRoom(new Room(rightId, rightType, rightType, 1_000_000, new Point((wallX + 18_000) / 2, 2000))).Violation);
        if (hasDoor)
            Assert.Null(floor.AddOpening(new Opening("D1", "W5", OpeningType.Door, 1000, 800, 2100, SillMm: 0)).Violation);
        return new Plan(PlanMode.Apartment, [floor]);
    }

    private static Plan CreateFourRooms(int bottomWallX)
    {
        var floor = new Floor(1, 0, 2800);
        AddWall(floor, "W1", -150, -150, 18_150, -150, 300);
        AddWall(floor, "W2", 18_150, -150, 18_150, 8150, 300);
        AddWall(floor, "W3", 18_150, 8150, -150, 8150, 300);
        AddWall(floor, "W4", -150, 8150, -150, -150, 300);
        AddWall(floor, "W50", -150, 4000, 18_150, 4000, 150);
        AddWall(floor, "W60", 9000, -150, 9000, 4000, 150);
        AddWall(floor, "W70", bottomWallX, 4000, bottomWallX, 8150, 150);
        AddRoom("bedroom", 1000, 1000);
        AddRoom("children", 17_000, 1000);
        AddRoom("bathroom", 1000, 7000);
        AddRoom("storage", 17_000, 7000);
        return new Plan(PlanMode.Apartment, [floor]);

        void AddRoom(string type, int x, int y) =>
            Assert.Null(floor.AddRoom(new Room(type, type, type, 1_000_000, new Point(x, y))).Violation);
    }

    private static void AddWall(Floor floor, string id, int x1, int y1, int x2, int y2, int thicknessMm) =>
        Assert.Null(floor.AddWall(Wall.Create(
            id, new Node($"{x1};{y1}", x1, y1), new Node($"{x2};{y2}", x2, y2), thicknessMm, 2800).Value).Violation);
}
