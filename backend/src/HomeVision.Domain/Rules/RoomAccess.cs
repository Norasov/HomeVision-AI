using HomeVision.Domain.Geometry;
using HomeVision.Domain.Planning;

namespace HomeVision.Domain.Rules;

/// <summary>Обходит помещения от входа через двери и лестницу.</summary>
internal static class RoomAccess
{
    /// <summary>
    /// Помещения, куда нельзя дойти, если насквозь проходить только через те, что разрешает canPass.
    /// Id повторяются на разных этажах, поэтому помещение запоминается вместе с номером этажа.
    /// </summary>
    public static IEnumerable<Room> FindUnreachable(Plan plan, Func<Room, bool> canPass)
    {
        var floors = PlanAreas.Calculate(plan).ToList();
        var doors = floors
            .SelectMany(x => x.Floor.Openings
                .Where(o => o.Type == OpeningType.Door)
                .Select(o => WallNeighbors.Find(x.Areas, x.Floor.Walls.First(w => w.Id == o.WallId)))
                .Select(sides => (x.Floor.Number, sides.First, sides.Second)))
            .ToList();
        var stairs = floors
            .SelectMany(x => x.Floor.Rooms.Where(r => r.Type == RoomCodes.Stairs).Select(r => (x.Floor.Number, Room: r)))
            .ToList();

        var reached = new HashSet<(int Floor, string Id)>();
        var queue = new Queue<(int Floor, Room Room)>();
        foreach (var (floor, areas) in floors.Where(x => x.Floor.Number == 1))
        {
            if (WallNeighbors.FindEntrance(floor, areas) is { } entrance)
            {
                var (first, second) = WallNeighbors.Find(areas, floor.Walls.First(w => w.Id == entrance.WallId));
                Visit(1, first ?? second);
            }
        }

        while (queue.TryDequeue(out var current))
        {
            if (!canPass(current.Room))
                continue;

            foreach (var (_, first, second) in doors.Where(d => d.Number == current.Floor))
            {
                if (first == current.Room)
                    Visit(current.Floor, second);
                else if (second == current.Room)
                    Visit(current.Floor, first);
            }

            // Стоят ли лестницы друг над другом, проверяет П-07
            if (current.Room.Type == RoomCodes.Stairs)
                stairs.ForEach(s => Visit(s.Number, s.Room));
        }

        return floors.SelectMany(x => x.Floor.Rooms.Where(r => !reached.Contains((x.Floor.Number, r.Id))));

        void Visit(int floor, Room? room)
        {
            if (room is not null && reached.Add((floor, room.Id)))
                queue.Enqueue((floor, room));
        }
    }
}
