using HomeVision.Domain.Geometry;
using HomeVision.Domain.Planning;

namespace HomeVision.Domain.Tests;

/// <summary>
/// Маленький двухэтажный дом 8,6 × 6,6 м на участке 20 × 20 м, улица на юге. На каждом этаже слева лестница
/// и под ней прихожая или холл, справа комната. Все этажи одинаковы, пока тест не поменяет стену лестницы.
/// </summary>
internal static class TestHouse
{
    public static readonly SiteObject Garage = new(SiteObjectType.Garage, new Area(13_000, 8_000, 3_500, 6_000));
    public static readonly SiteObject Driveway = new(SiteObjectType.Driveway, new Area(13_000, 14_000, 3_500, 6_000));
    public static readonly SiteObject Pool = new(SiteObjectType.Pool, new Area(12_500, 1_500, 4_000, 4_000), MarginMm: 1_500);

    public static Plan Create(
        int secondStairsWallY = 2_075, bool hasStairsDoor = true, bool hasTerraceDoor = false, bool hasEntrance = true) => new(
        PlanMode.House,
        [
            CreateFloor(1, "hallway", "living", 2_075, hasStairsDoor: true, hasEntrance, hasTerraceDoor),
            CreateFloor(2, "hall", "bedroom", secondStairsWallY, hasStairsDoor, hasEntrance: false, hasTerraceDoor: false)
        ],
        HouseOffset: new Point(1_300, 5_300),
        new SitePlan(20_000, 20_000, Side.South, [Driveway, Garage, Pool], []));

    public static Plan WithObjects(params SiteObject[] objects)
    {
        var plan = Create();
        return plan with { Site = plan.Site! with { Objects = objects } };
    }

    public static Brief CreateBrief(params RoomRequest[] rooms) => new(
        PlanMode.House, 8_600, 6_600, IsAssumed: false, Side.South, Enum.GetValues<Side>(), rooms,
        new HouseBrief(
            Floors: 2, Residents: null, SiteWidthMm: 20_000, SiteLengthMm: 20_000, IsSiteAssumed: false, MarginMm: 1_000,
            DrivewayMinWidthMm: 3_000, DrivewayMinAreaMm2: 20_000_000,
            [new SiteObjectRequest(SiteObjectType.Garage, 3_500, 6_000, 0, Required: true)]));

    public static RoomRequest Request(string type, int? floor, int count = 1) =>
        new(type, type, count, 0, IsAreaAssumed: true, 0, 0, NeedsWindow: false, Required: true, floor);

    private static Floor CreateFloor(
        int number, string center, string room, int stairsWallY, bool hasStairsDoor, bool hasEntrance, bool hasTerraceDoor)
    {
        var floor = new Floor(number, (number - 1) * 3_000, 2_800);
        foreach (var wall in TestPlans.CreateRectangle(8_000, 6_000).Walls)
            Assert.Null(floor.AddWall(
                Wall.Create(wall.Id, wall.From, wall.To, wall.ThicknessMm, wall.HeightMm, isExternal: true).Value).Violation);
        Assert.Null(floor.AddWall(TestPlans.CreateWall("W20", 4_075, -150, 4_075, 6_150)).Violation);
        Assert.Null(floor.AddWall(TestPlans.CreateWall("W30", -150, stairsWallY, 4_075, stairsWallY)).Violation);

        AddDoor("D1", 4_075, 4_000);
        if (hasStairsDoor)
            AddDoor("D2", 2_000, stairsWallY);
        if (hasEntrance)
            AddDoor("D3", 2_000, 6_150);
        if (hasTerraceDoor)
            AddDoor("D4", 8_150, 3_000);

        Assert.Null(floor.AddRoom(new Room($"S{number}", "stairs", "Лестница", 0, new Point(500, 500))).Violation);
        Assert.Null(floor.AddRoom(new Room($"C{number}", center, center, 0, new Point(500, 5_500))).Violation);
        Assert.Null(floor.AddRoom(new Room($"R{number}", room, room, 0, new Point(7_000, 5_500))).Violation);
        return floor;

        // Дверь в середине той стены, которая проходит через точку
        void AddDoor(string id, int x, int y)
        {
            var wall = floor.Walls.First(w =>
                x >= Math.Min(w.From.X, w.To.X) && x <= Math.Max(w.From.X, w.To.X)
                && y >= Math.Min(w.From.Y, w.To.Y) && y <= Math.Max(w.From.Y, w.To.Y));
            Assert.Null(floor.AddOpening(TestPlans.CreateDoor(id, wall.Id, (wall.LengthMm - 800) / 2)).Violation);
        }
    }
}
