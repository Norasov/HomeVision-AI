using HomeVision.Domain.Planning;

namespace HomeVision.Domain.Geometry;

/// <summary>Внутренние контуры помещений и внутренний контур всего этажа вдоль наружных стен.</summary>
public sealed record FloorRegions(IReadOnlyList<Contour> Regions, Contour Outline);

/// <summary>
/// Находит замкнутые области (Г-14). У каждой стены две стороны. Идём вдоль стороны, держа область справа,
/// и в каждом узле сворачиваем как можно правее, пока не вернёмся в начало. Так каждая сторона
/// попадает ровно в один обход, а каждый обход очерчивает одну область.
/// </summary>
public static class RegionFinder
{
    public static Result<FloorRegions> Find(IReadOnlyList<Wall> walls)
    {
        if (walls.Count == 0)
            return Fail("На этаже нет стен.");

        // По часовой стрелке (площадь по осям больше нуля) обходятся области внутри,
        // против часовой — пространство снаружи. Снаружи один обход на каждую связанную группу стен.
        var loops = TraceLoops(walls).ToLookup(loop => new Contour([.. loop.Select(s => s.Start.Position)]).AreaMm2 > 0);
        var regions = loops[true].Select(ShiftInside).ToList();
        var outerLoops = loops[false].ToList();

        if (outerLoops.Count > 1)
            return Fail("Стены этажа не связаны между собой.");

        var outer = outerLoops[0];
        var outerSides = outer.ToHashSet();
        foreach (var side in outer)
        {
            if (outerSides.Contains(side.Opposite))
                return Fail($"Стена {side.Wall.Id} не ограничивает ни одно помещение.");
        }

        // Те же наружные стены, но с внутренней стороны
        var outline = ShiftInside([.. outer.Select(s => s.Opposite).Reverse()]);
        return Result<FloorRegions>.Ok(new FloorRegions(regions, outline));

        static Result<FloorRegions> Fail(string message) => Result<FloorRegions>.Fail("Г-14", message);
    }

    private static List<List<WallSide>> TraceLoops(IReadOnlyList<Wall> walls)
    {
        // Порядок обхода задаёт список стен, а не словарь: результат всегда одинаковый
        var sides = walls.SelectMany(w => new[] { new WallSide(w, true), new WallSide(w, false) }).ToList();
        var sideByStart = sides.ToDictionary(s => (s.Start, s.Direction));
        var visited = new HashSet<WallSide>();
        var loops = new List<List<WallSide>>();

        foreach (var first in sides)
        {
            if (visited.Contains(first))
                continue;

            var loop = new List<WallSide>();
            for (var side = first; visited.Add(side); side = GetNext(side, sideByStart))
                loop.Add(side);
            loops.Add(loop);
        }

        return loops;
    }

    /// <summary>Поворот в узле: направо, прямо, налево, а в тупике — назад по другой стороне той же стены.</summary>
    private static WallSide GetNext(WallSide side, Dictionary<(Node, int), WallSide> sideByStart)
    {
        foreach (var turn in new[] { 1, 0, 3 })
        {
            if (sideByStart.TryGetValue((side.End, (side.Direction + turn) % 4), out var next))
                return next;
        }

        return side.Opposite;
    }

    /// <summary>Сдвигает каждую сторону внутрь области на половину толщины её стены.</summary>
    private static Contour ShiftInside(List<WallSide> loop)
    {
        var points = new List<Point>();
        for (var i = 0; i < loop.Count; i++)
        {
            var previous = loop[(i + loop.Count - 1) % loop.Count];
            var current = loop[i];
            var corner = current.Start.Position;

            if (previous.Wall.IsHorizontal != current.Wall.IsHorizontal)
            {
                // Угол: одна стена сдвигает точку по X, другая по Y
                points.Add(current.ShiftRight(previous.ShiftRight(corner)));
                continue;
            }

            // Прямая или тупик. Если грань не меняется, точка не нужна, иначе получается уступ
            var end = previous.ShiftRight(corner);
            var start = current.ShiftRight(corner);
            if (end != start)
                points.AddRange([end, start]);
        }

        return new Contour(points);
    }

    /// <summary>Одна из двух сторон стены вместе с направлением обхода.</summary>
    private readonly record struct WallSide(Wall Wall, bool IsForward)
    {
        public Node Start => IsForward ? Wall.From : Wall.To;

        public Node End => IsForward ? Wall.To : Wall.From;

        public WallSide Opposite => this with { IsForward = !IsForward };

        /// <summary>По часовой стрелке: 0 — вправо, 1 — вниз, 2 — влево, 3 — вверх.</summary>
        public int Direction => Wall.IsHorizontal
            ? (End.X > Start.X ? 0 : 2)
            : (End.Y > Start.Y ? 1 : 3);

        /// <summary>Переносит точку с оси на грань, которая находится справа по ходу обхода.</summary>
        public Point ShiftRight(Point point) => Direction switch
        {
            0 => point with { Y = point.Y + Wall.HalfThicknessMm },
            1 => point with { X = point.X - Wall.HalfThicknessMm },
            2 => point with { Y = point.Y - Wall.HalfThicknessMm },
            _ => point with { X = point.X + Wall.HalfThicknessMm }
        };
    }
}
