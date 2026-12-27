using HomeVision.Domain.Geometry;
using HomeVision.Domain.Planning;
using HomeVision.Domain.Rules;

namespace HomeVision.Domain.Tests;

/// <summary>Каждая проверка пропускает правильный дом и замечает одну намеренную ошибку.</summary>
public class HouseRuleTests
{
    public static TheoryData<IPlanRule> AllRules =>
        [new BoundsRule(), new RequiredRoomsRule(), new AccessRule(), new PrivacyRule(), new StairsRule(), new SiteAccessRule(), new HouseMarginRule()];

    [Theory]
    [MemberData(nameof(AllRules))]
    public void Check_CorrectHouse_FindsNoViolations(IPlanRule rule)
    {
        // Arrange
        var brief = TestHouse.CreateBrief(TestHouse.Request("living", 1), TestHouse.Request("bedroom", 2));

        // Act
        var violations = rule.Check(TestHouse.Create(), brief);

        // Assert
        Assert.Empty(violations);
    }

    [Theory]
    [MemberData(nameof(AllRules))]
    public void Check_Apartment_HouseRulesDoNotApply(IPlanRule rule)
    {
        // Arrange
        var brief = new Brief(PlanMode.Apartment, 10_000, 6_500, false, Side.South, [Side.North], []);

        // Act
        var violations = rule.Check(ControlApartment.Create(), brief);

        // Assert
        Assert.Empty(violations);
    }

    public static TheoryData<Area, bool> PoolPlaces => new()
    {
        { new Area(12_500, 1_500, 4_000, 4_000), true },
        { new Area(12_500, 1_499, 4_000, 4_000), false },    // проход вокруг бассейна выходит за границу
        { new Area(12_500, 2_500, 4_000, 4_000), true },     // проход вплотную к гаражу
        { new Area(12_500, 2_501, 4_000, 4_000), false },
        { new Area(4_000, 6_000, 1_000, 1_000), false }      // внутри дома
    };

    [Theory]
    [MemberData(nameof(PoolPlaces))]
    public void BoundsCheck_PoolPlace_DependsOnWalkway(Area pool, bool isAllowed)
    {
        // Arrange
        var plan = TestHouse.WithObjects(TestHouse.Driveway, TestHouse.Garage, TestHouse.Pool with { Area = pool });

        // Act
        var violations = new BoundsRule().Check(plan, TestHouse.CreateBrief());

        // Assert
        Assert.Equal(isAllowed, violations.Count == 0);
        Assert.All(violations, v => Assert.Equal("П-01", v.Code));
    }

    [Fact]
    public void BoundsCheck_HouseLargerThanBrief_ReturnsViolationForEachFloor()
    {
        // Arrange: размеры дома в анкете — по наружным граням
        var brief = TestHouse.CreateBrief() with { WidthMm = 8_590 };

        // Act
        var violations = new BoundsRule().Check(TestHouse.Create(), brief);

        // Assert
        Assert.Equal(["П-01", "П-01"], violations.Select(v => v.Code));
    }

    [Theory]
    [InlineData("bedroom", 2, 0)]
    [InlineData("bedroom", null, 0)]
    [InlineData("bedroom", 1, 1)]    // спальня есть, но на другом этаже
    [InlineData("living", 2, 1)]
    public void RequiredRoomsCheck_RoomWithFloor_ComparesFloor(string type, int? floor, int expected)
    {
        // Arrange
        var brief = TestHouse.CreateBrief(TestHouse.Request(type, floor));

        // Act
        var violations = new RequiredRoomsRule().Check(TestHouse.Create(), brief);

        // Assert
        Assert.Equal(expected, violations.Count);
        Assert.All(violations, v => Assert.Equal("П-02", v.Code));
    }

    [Fact]
    public void RequiredRoomsCheck_FixedAndFreeRoomsOfSameType_CountsBoth()
    {
        // Arrange: одна спальня нужна на втором этаже и ещё одна на любом, а в доме только одна
        var brief = TestHouse.CreateBrief(TestHouse.Request("bedroom", 2), TestHouse.Request("bedroom", null));

        // Act
        var violations = new RequiredRoomsRule().Check(TestHouse.Create(), brief);

        // Assert
        Assert.Single(violations);
    }

    [Fact]
    public void RequiredRoomsCheck_RequiredGarageMissing_ReturnsViolation()
    {
        // Arrange
        var plan = TestHouse.WithObjects(TestHouse.Pool);

        // Act
        var violations = new RequiredRoomsRule().Check(plan, TestHouse.CreateBrief());

        // Assert
        Assert.Contains("гараж", Assert.Single(violations).Message);
    }

    [Fact]
    public void AccessCheck_SecondFloorWithoutStairsDoor_ReportsItsRooms()
    {
        // Arrange
        var plan = TestHouse.Create(hasStairsDoor: false);

        // Act
        var violations = new AccessRule().Check(plan, TestHouse.CreateBrief());

        // Assert: на лестницу подняться можно, а из неё выйти нельзя
        Assert.Equal(["hall: нельзя попасть от входа.", "bedroom: нельзя попасть от входа."], violations.Select(v => v.Message));
    }

    [Fact]
    public void AccessCheck_OnlyTerraceDoor_IsNotEntrance()
    {
        // Arrange
        var plan = TestHouse.Create(hasEntrance: false, hasTerraceDoor: true);

        // Act
        var violations = new AccessRule().Check(plan, TestHouse.CreateBrief());

        // Assert
        Assert.Equal(6, violations.Count);
    }

    [Fact]
    public void StairsCheck_StairsShifted_ReturnsViolation()
    {
        // Arrange
        var plan = TestHouse.Create(secondStairsWallY: 2_085);

        // Act
        var violations = new StairsRule().Check(plan, TestHouse.CreateBrief());

        // Assert
        Assert.Equal("П-07", Assert.Single(violations).Code);
    }

    [Fact]
    public void StairsCheck_FloorMissing_ReturnsViolation()
    {
        // Arrange
        var plan = TestHouse.Create();
        plan = plan with { Floors = [plan.Floors[0]] };

        // Act
        var violations = new StairsRule().Check(plan, TestHouse.CreateBrief());

        // Assert
        Assert.Equal("П-07", Assert.Single(violations).Code);
    }

    public static TheoryData<Area?, bool> DrivewayPlaces => new()
    {
        { new Area(13_000, 14_000, 3_500, 6_000), true },
        { new Area(12_000, 14_000, 4_500, 6_000), true },
        { null, false },                                     // въезда нет
        { new Area(13_000, 14_000, 3_500, 5_900), false },   // не доходит до улицы
        { new Area(13_000, 14_100, 3_500, 5_900), false },   // не доходит до гаража
        { new Area(13_100, 14_000, 3_500, 6_000), false },   // гараж не целиком напротив въезда
        { new Area(2_000, 14_000, 14_500, 6_000), true }     // по въезду можно и пройти к дому
    };

    [Theory]
    [MemberData(nameof(DrivewayPlaces))]
    public void SiteAccessCheck_DrivewayPlace_MustJoinStreetAndGarage(Area? driveway, bool isAllowed)
    {
        // Arrange
        var plan = driveway is { } area
            ? TestHouse.WithObjects(TestHouse.Driveway with { Area = area }, TestHouse.Garage)
            : TestHouse.WithObjects(TestHouse.Garage);

        // Act
        var violations = new SiteAccessRule().Check(plan, TestHouse.CreateBrief());

        // Assert
        Assert.Equal(isAllowed, violations.Count == 0);
        Assert.All(violations, v => Assert.Equal("П-08", v.Code));
    }

    [Theory]
    [InlineData(2_000, 1)]     // бассейн вплотную к дорожке, его проход её перекрывает
    [InlineData(360, 0)]       // проход заканчивается перед дорожкой
    [InlineData(370, 1)]
    [InlineData(7_000, 0)]
    public void SiteAccessCheck_PoolBeforeEntrance_BlocksWalkway(int x, int expected)
    {
        // Arrange: дорожка к двери начинается на X = 2863
        var pool = TestHouse.Pool with { Area = new Area(x, 14_000, 1_000, 1_000) };

        // Act
        var violations = new SiteAccessRule().Check(
            TestHouse.WithObjects(TestHouse.Driveway, TestHouse.Garage, pool), TestHouse.CreateBrief());

        // Assert
        Assert.Equal(expected, violations.Count);
    }

    [Fact]
    public void SiteAccessCheck_HouseWithoutEntrance_ReturnsViolation()
    {
        // Arrange
        var plan = TestHouse.Create(hasEntrance: false);

        // Act
        var violations = new SiteAccessRule().Check(plan, TestHouse.CreateBrief());

        // Assert
        Assert.Equal("П-08", Assert.Single(violations).Code);
    }

    [Theory]
    [InlineData(1_300, 1_300, true)]       // ровно метр от левой и верхней границ
    [InlineData(1_299, 1_300, false)]
    [InlineData(1_300, 1_299, false)]
    [InlineData(10_700, 12_700, true)]     // ровно метр от правой и нижней
    [InlineData(10_701, 12_700, false)]
    [InlineData(10_700, 12_701, false)]
    public void HouseMarginCheck_HouseOffset_KeepsMarginOnEverySide(int x, int y, bool isAllowed)
    {
        // Arrange
        var plan = TestHouse.Create() with { HouseOffset = new Point(x, y) };

        // Act
        var violations = new HouseMarginRule().Check(plan, TestHouse.CreateBrief());

        // Assert
        Assert.Equal(isAllowed, violations.Count == 0);
        Assert.All(violations, v => Assert.Equal("П-09", v.Code));
    }
}
