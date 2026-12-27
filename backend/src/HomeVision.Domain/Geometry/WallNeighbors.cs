using HomeVision.Domain.Planning;

namespace HomeVision.Domain.Geometry;

/// <summary>Определяет, какие помещения находятся по сторонам стены.</summary>
public static class WallNeighbors
{
    /// <summary>Помещения по обе стороны: сверху и снизу у горизонтальной стены, слева и справа у вертикальной.</summary>
    public static (Room? First, Room? Second) Find(FloorAreas areas, Wall wall) => wall.IsHorizontal
        ? (FindRoom(areas, wall, Side.North), FindRoom(areas, wall, Side.South))
        : (FindRoom(areas, wall, Side.West), FindRoom(areas, wall, Side.East));

    /// <summary>Сторона света, на которую выходит наружная стена. У внутренней стены её нет.</summary>
    public static Side? FindOuterSide(FloorAreas areas, Wall wall) => Find(areas, wall) switch
    {
        (null, not null) => wall.IsHorizontal ? Side.North : Side.West,
        (not null, null) => wall.IsHorizontal ? Side.South : Side.East,
        _ => null
    };

    /// <summary>Входная дверь — наружная дверь прихожей. Дверь из кухни на террасу входом не считается.</summary>
    public static Opening? FindEntrance(Floor floor, FloorAreas areas) => floor.Openings.FirstOrDefault(o =>
    {
        if (o.Type != OpeningType.Door)
            return false;
        var (first, second) = Find(areas, floor.Walls.First(w => w.Id == o.WallId));
        return (first is null || second is null) && (first ?? second)?.Type == RoomCodes.Hallway;
    });

    private static Room? FindRoom(FloorAreas areas, Wall wall, Side side)
    {
        // Отрезок стены между узлами граничит с одним помещением, поэтому хватает точки у его середины
        var x = (wall.From.X + wall.To.X) / 2;
        var y = (wall.From.Y + wall.To.Y) / 2;
        var distance = wall.HalfThicknessMm + 1;
        var point = side switch
        {
            Side.North => new Point(x, y - distance),
            Side.South => new Point(x, y + distance),
            Side.West => new Point(x - distance, y),
            _ => new Point(x + distance, y)
        };
        return areas.Rooms.FirstOrDefault(r => r.Contour.Contains(point))?.Room;
    }
}
