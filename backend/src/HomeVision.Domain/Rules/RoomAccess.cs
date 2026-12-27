using HomeVision.Domain.Geometry;
using HomeVision.Domain.Planning;

namespace HomeVision.Domain.Rules;

/// <summary>Обходит помещения от входной двери. Лестницы и второй этаж добавятся на этапе 6.</summary>
internal static class RoomAccess
{
    /// <summary>Id помещений, куда можно дойти, если насквозь проходить только через те, что разрешает canPass.</summary>
    public static HashSet<string> FindReachable(Floor floor, FloorAreas areas, Func<Room, bool> canPass)
    {
        var doors = floor.Openings
            .Where(o => o.Type == OpeningType.Door)
            .Select(o => WallNeighbors.Find(areas, floor.Walls.First(w => w.Id == o.WallId)))
            .ToList();

        var reached = new HashSet<string>();
        var queue = new Queue<Room>();

        // У входной двери помещение только с одной стороны
        foreach (var (first, second) in doors.Where(d => d.First is null || d.Second is null))
            Visit(first ?? second);

        while (queue.TryDequeue(out var room))
        {
            if (!canPass(room))
                continue;

            foreach (var (first, second) in doors)
            {
                if (first == room)
                    Visit(second);
                else if (second == room)
                    Visit(first);
            }
        }

        return reached;

        void Visit(Room? room)
        {
            if (room is not null && reached.Add(room.Id))
                queue.Enqueue(room);
        }
    }
}
