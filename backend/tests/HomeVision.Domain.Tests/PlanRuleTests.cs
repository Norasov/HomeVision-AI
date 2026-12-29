using HomeVision.Domain.Planning;
using HomeVision.Domain.Rules;

namespace HomeVision.Domain.Tests;

/// <summary>Каждая проверка должна пропускать контрольную квартиру и замечать одну намеренную ошибку в ней.</summary>
public class PlanRuleTests
{
    private const long SquareMeter = 1_000_000;

    public static TheoryData<IPlanRule> AllRules =>
        [new BoundsRule(), new RequiredRoomsRule(), new RoomSizeRule(), new AccessRule(), new PrivacyRule(), new WindowRule()];

    [Theory]
    [MemberData(nameof(AllRules))]
    public void Check_ControlApartment_FindsNoViolations(IPlanRule rule)
    {
        // Arrange
        var plan = ControlApartment.Create();

        // Act
        var violations = rule.Check(plan, CreateBrief());

        // Assert
        Assert.Empty(violations);
    }

    [Theory]
    [InlineData(9_990, 6_500)]
    [InlineData(10_000, 6_490)]
    public void BoundsCheck_PlanLargerThanBrief_ReturnsViolation(int widthMm, int lengthMm)
    {
        // Arrange
        var brief = CreateBrief() with { WidthMm = widthMm, LengthMm = lengthMm };

        // Act
        var violations = new BoundsRule().Check(ControlApartment.Create(), brief);

        // Assert
        Assert.Equal("П-01", Assert.Single(violations).Code);
    }

    [Fact]
    public void BoundsCheck_AreaWithoutRoom_ReturnsViolation()
    {
        // Arrange
        var plan = Rebuild(rooms: r => r.Id != "R5");

        // Act
        var violations = new BoundsRule().Check(plan, CreateBrief());

        // Assert
        Assert.Equal("П-01", Assert.Single(violations).Code);
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]    // желательная комната не обязательна
    public void RequiredRoomsCheck_SecondBathroomMissing_DependsOnRequired(bool required, int expected)
    {
        // Arrange
        var brief = CreateBrief();
        brief = brief with { Rooms = [.. brief.Rooms, CreateRequest("bathroom", required: required)] };

        // Act
        var violations = new RequiredRoomsRule().Check(ControlApartment.Create(), brief);

        // Assert
        Assert.Equal(expected, violations.Count);
        Assert.All(violations, v => Assert.Equal("П-02", v.Code));
    }

    [Theory]
    [InlineData(4_600_000, 2000, 0)]    // ровно фактические площадь и ширина санузла
    [InlineData(4_600_001, 2000, 1)]
    [InlineData(4_600_000, 2001, 1)]
    public void RoomSizeCheck_BathroomMinimum_IsInclusive(long minAreaMm2, int minWidthMm, int expected)
    {
        // Arrange
        var brief = CreateBrief();
        brief = brief with
        {
            Rooms = [.. brief.Rooms.Select(r => r.Type == "bathroom"
                ? r with { MinAreaMm2 = minAreaMm2, MinWidthMm = minWidthMm }
                : r)]
        };

        // Act
        var violations = new RoomSizeRule().Check(ControlApartment.Create(), brief);

        // Assert
        Assert.Equal(expected, violations.Count);
        Assert.All(violations, v => Assert.Equal("П-03", v.Code));
    }

    // Туалет и котельная не должны вытягиваться в коридор, остальным комнатам форму не ограничивают
    [Theory]
    [InlineData("toilet", 2_400, 0)]
    [InlineData("toilet", 2_410, 1)]
    [InlineData("boiler", 2_410, 1)]
    [InlineData("bathroom", 2_410, 0)]
    public void RoomSizeCheck_LongRoom_DependsOnType(string type, int lengthMm, int expected)
    {
        // Arrange
        var floor = TestPlans.CreateRectangle(1_200, lengthMm);
        Assert.Null(floor.AddRoom(new Room("R1", type, type, DesiredAreaMm2: 0, new Point(600, 1_000))).Violation);
        var brief = CreateBrief() with { Rooms = [CreateRequest(type)] };

        // Act
        var violations = new RoomSizeRule().Check(new Plan(PlanMode.House, [floor]), brief);

        // Assert
        Assert.Equal(expected, violations.Count);
        Assert.All(violations, v => Assert.Equal("П-03", v.Code));
    }

    [Theory]
    [InlineData("D5", 1)]    // нет двери санузла
    [InlineData("D1", 5)]    // нет входной двери: недоступно всё
    public void AccessCheck_DoorRemoved_ReportsUnreachableRooms(string doorId, int expected)
    {
        // Arrange
        var plan = Rebuild(openings: o => o.Id != doorId);

        // Act
        var violations = new AccessRule().Check(plan, CreateBrief());

        // Assert
        Assert.Equal(expected, violations.Count);
        Assert.All(violations, v => Assert.Equal("П-04", v.Code));
    }

    [Theory]
    [InlineData("children", 1)]    // в детскую только через спальню родителей
    [InlineData("wardrobe", 0)]    // в гардеробную через спальню можно
    [InlineData("toilet", 1)]      // гости не должны ходить через спальню
    [InlineData("boiler", 1)]
    public void PrivacyCheck_RoomBehindBedroom_DependsOnType(string type, int expected)
    {
        // Arrange
        var plan = Rebuild(
            openings: o => o.Id != "D3",
            roomType: r => r.Id == "R2" ? type : r.Type,
            extra: new Opening("D9", "W15", OpeningType.Door, 1000, 800, 2100, 0));

        // Act
        var violations = new PrivacyRule().Check(plan, CreateBrief());

        // Assert
        Assert.Equal(expected, violations.Count);
        Assert.All(violations, v => Assert.Equal("П-05", v.Code));
        Assert.Empty(new AccessRule().Check(plan, CreateBrief()));
    }

    [Theory]
    [InlineData("toilet", 1)]
    [InlineData("boiler", 1)]
    [InlineData("wardrobe", 0)]
    public void PrivacyCheck_BedroomBehindRoom_DependsOnType(string type, int expected)
    {
        // Arrange: дверь спальни ведёт не в прихожую, а в соседнюю комнату
        var plan = Rebuild(
            openings: o => o.Id != "D4",
            roomType: r => r.Id == "R5" ? type : r.Type,
            extra: new Opening("D9", "W9", OpeningType.Door, 1000, 800, 2100, 0));

        // Act
        var violations = new PrivacyRule().Check(plan, CreateBrief());

        // Assert
        Assert.Equal(expected, violations.Count);
    }

    [Fact]
    public void WindowCheck_BedroomWithoutWindow_ReturnsViolation()
    {
        // Arrange
        var plan = Rebuild(openings: o => o.Id != "O3");

        // Act
        var violations = new WindowRule().Check(plan, CreateBrief());

        // Assert
        var violation = Assert.Single(violations);
        Assert.Equal("П-06", violation.Code);
        Assert.Contains("Спальня родителей", violation.Message);
    }

    [Fact]
    public void WindowCheck_WindowsOnForbiddenSide_ReturnsViolations()
    {
        // Arrange: два окна контрольной квартиры выходят на север
        var brief = CreateBrief() with { WindowSides = [Side.West] };

        // Act
        var violations = new WindowRule().Check(ControlApartment.Create(), brief);

        // Assert
        Assert.Equal(2, violations.Count);
    }

    private static Brief CreateBrief() => new(
        PlanMode.Apartment, 10_000, 6_500, IsAssumed: false, Side.South, [Side.North, Side.West],
        [
            CreateRequest("kitchenLiving", 20 * SquareMeter, 3000, needsWindow: true),
            CreateRequest("children", 9 * SquareMeter, 2200, needsWindow: true),
            CreateRequest("bedroom", 10 * SquareMeter, 2500, needsWindow: true),
            CreateRequest("hallway", 3 * SquareMeter, 1200),
            CreateRequest("bathroom", 3_500_000, 1500)
        ]);

    private static RoomRequest CreateRequest(
        string type, long minAreaMm2 = 0, int minWidthMm = 0, bool needsWindow = false, bool required = true) =>
        new(type, type, Count: 1, DesiredAreaMm2: minAreaMm2, IsAreaAssumed: true, minAreaMm2, minWidthMm, needsWindow, required);

    /// <summary>Контрольная квартира без части проёмов или помещений.</summary>
    private static Plan Rebuild(
        Func<Opening, bool>? openings = null, Func<Room, bool>? rooms = null,
        Func<Room, string>? roomType = null, Opening? extra = null)
    {
        var source = ControlApartment.Create().Floors[0];
        var floor = new Floor(source.Number, source.ElevationMm, source.HeightMm);
        foreach (var wall in source.Walls)
            Assert.Null(floor.AddWall(wall).Violation);
        foreach (var opening in source.Openings.Where(openings ?? (_ => true)))
            Assert.Null(floor.AddOpening(opening).Violation);
        if (extra is not null)
            Assert.Null(floor.AddOpening(extra).Violation);
        foreach (var room in source.Rooms.Where(rooms ?? (_ => true)))
            Assert.Null(floor.AddRoom(room with { Type = roomType?.Invoke(room) ?? room.Type }).Violation);
        return new Plan(PlanMode.Apartment, [floor]);
    }
}
