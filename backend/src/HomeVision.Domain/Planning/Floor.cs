using HomeVision.Domain.Geometry;

namespace HomeVision.Domain.Planning;

/// <summary>
/// Этаж. Каждая операция сначала проверяет все правила на копии и только затем сохраняет её,
/// поэтому после отказа этаж остаётся прежним.
/// </summary>
public sealed class Floor(int number, int elevationMm, int heightMm)
{
    private List<Wall> _walls = [];
    private List<Opening> _openings = [];
    private readonly List<Room> _rooms = [];

    public int Number { get; } = number;

    /// <summary>Высота пола этажа над полом первого.</summary>
    public int ElevationMm { get; } = elevationMm;

    public int HeightMm { get; } = heightMm;

    public IReadOnlyList<Wall> Walls => _walls;

    public IReadOnlyList<Opening> Openings => _openings;

    public IReadOnlyList<Room> Rooms => _rooms;

    /// <summary>Узлы отдельно не хранятся: это концы стен без повторов.</summary>
    public IReadOnlyList<Node> Nodes => GetNodes(_walls);

    /// <summary>
    /// Добавляет стену. В точках встречи с другими стенами создаёт узлы и делит стены на отрезки (Г-09).
    /// Возвращает отрезки новой стены по порядку от её начала.
    /// </summary>
    public Result<IReadOnlyList<Wall>> AddWall(Wall wall)
    {
        if (_walls.Any(w => w.Id == wall.Id))
            return Fail("Г-08", $"Стена {wall.Id} уже есть на этаже.");

        var overlapped = _walls.Find(w => WallGeometry.Overlap(w, wall));
        if (overlapped is not null)
            return Fail("Г-10", $"Стена {wall.Id} накладывается на стену {overlapped.Id}.");

        // Г-10: новый конец стены в точке существующего узла заменяется этим узлом
        var nodes = GetNodes(_walls);
        foreach (var end in new[] { wall.From, wall.To })
        {
            if (nodes.Exists(n => n.Position == end.Position))
                continue;
            if (nodes.Exists(n => n.Id == end.Id))
                return Fail("Г-10", $"Узел {end.Id} уже есть в другой точке.");
            nodes.Add(end);
        }

        var walls = _walls.ToList();
        var openings = _openings.ToList();
        var wallIds = walls.Select(w => w.Id).Append(wall.Id).ToHashSet();
        var stops = new List<Node> { FindNode(nodes, wall.From.Position), FindNode(nodes, wall.To.Position) };

        foreach (var existing in _walls)
        {
            if (WallGeometry.FindMeetingPoint(existing, wall) is not { } point)
                continue;

            var node = nodes.Find(n => n.Position == point);
            if (node is null)
            {
                node = new Node(NextId("N", nodes.Select(n => n.Id).ToHashSet()), point.X, point.Y);
                nodes.Add(node);
            }

            if (!stops.Contains(node))
                stops.Add(node);

            if (node == existing.From || node == existing.To)
                continue;

            var cutOpening = SplitWall(existing, node, NextId("W", wallIds), walls, openings);
            if (cutOpening is not null)
                return Fail("Г-13", $"Стена {wall.Id} попадает в проём {cutOpening.Id}.");
        }

        // Новая стена делится во всех точках встречи, по порядку от её начала
        stops = [.. stops.OrderBy(n => DistanceFromStart(wall, n))];
        var segments = new List<Wall>();
        for (var i = 1; i < stops.Count; i++)
            segments.Add(wall.Segment(i == 1 ? wall.Id : NextId("W", wallIds), stops[i - 1], stops[i]));
        walls.AddRange(segments);

        // Примыкающая стена могла задеть проём своей толщиной, хотя ось прошла мимо (Г-11)
        foreach (var opening in openings)
        {
            if (CheckOpening(opening, walls, openings) is { } violation)
                return Fail(violation.Code, violation.Message);
        }

        _walls = walls;
        _openings = openings;
        return Result<IReadOnlyList<Wall>>.Ok(segments);

        static Result<IReadOnlyList<Wall>> Fail(string code, string message) =>
            Result<IReadOnlyList<Wall>>.Fail(code, message);
    }

    public Result<Opening> AddOpening(Opening opening)
    {
        if (_openings.Exists(o => o.Id == opening.Id))
            return Result<Opening>.Fail("Г-12", $"Проём {opening.Id} уже есть на этаже.");

        if (CheckOpening(opening, _walls, _openings) is { } violation)
            return Result<Opening>.Fail(violation.Code, violation.Message);

        _openings.Add(opening);
        return Result<Opening>.Ok(opening);
    }

    /// <summary>Добавляет помещение. Попала ли опорная точка в свою область, проверяет AreaCalculator (Г-15).</summary>
    public Result<Room> AddRoom(Room room)
    {
        if (_rooms.Exists(r => r.Id == room.Id))
            return Result<Room>.Fail("Г-15", $"Помещение {room.Id} уже есть на этаже.");

        _rooms.Add(room);
        return Result<Room>.Ok(room);
    }

    /// <summary>
    /// Делит стену в узле и переносит её проёмы на нужный отрезок (Г-13).
    /// Возвращает проём, в который попала точка деления, или null.
    /// </summary>
    private static Opening? SplitWall(
        Wall wall, Node node, string secondId, List<Wall> walls, List<Opening> openings)
    {
        var splitAt = DistanceFromStart(wall, node);

        for (var i = 0; i < openings.Count; i++)
        {
            var opening = openings[i];
            if (opening.WallId != wall.Id || opening.EndMm <= splitAt)
                continue;
            if (opening.OffsetMm < splitAt)
                return opening;

            openings[i] = opening with { WallId = secondId, OffsetMm = opening.OffsetMm - splitAt };
        }

        var index = walls.IndexOf(wall);
        walls[index] = wall.Segment(wall.Id, wall.From, node);
        walls.Insert(index + 1, wall.Segment(secondId, node, wall.To));
        return null;
    }

    private static PlanViolation? CheckOpening(Opening opening, List<Wall> walls, List<Opening> openings)
    {
        var wall = walls.Find(w => w.Id == opening.WallId);
        if (wall is null)
            return new PlanViolation("Г-11", $"Проём {opening.Id}: стены {opening.WallId} нет на этаже.");

        var start = AdjoiningHalfThickness(wall, wall.From, walls);
        var end = wall.LengthMm - AdjoiningHalfThickness(wall, wall.To, walls);
        if (opening.WidthMm <= 0 || opening.OffsetMm < start || opening.EndMm > end)
            return new PlanViolation("Г-11", $"Проём {opening.Id} не помещается на стене {wall.Id}.");

        if (opening.SillMm < 0 || opening.HeightMm <= 0 || opening.TopMm > wall.HeightMm)
            return new PlanViolation("Г-12", $"Проём {opening.Id} не помещается по высоте стены {wall.Id}.");

        var other = openings.Find(o => o.Id != opening.Id && o.WallId == wall.Id
            && o.OffsetMm < opening.EndMm && opening.OffsetMm < o.EndMm
            && o.SillMm < opening.TopMm && opening.SillMm < o.TopMm);
        return other is null
            ? null
            : new PlanViolation("Г-12", $"Проёмы {opening.Id} и {other.Id} пересекаются.");
    }

    /// <summary>Сколько миллиметров у конца стены занимает толщина перпендикулярных стен.</summary>
    private static int AdjoiningHalfThickness(Wall wall, Node end, List<Wall> walls) => walls
        .Where(w => w.IsHorizontal != wall.IsHorizontal && (w.From == end || w.To == end))
        .Select(w => w.HalfThicknessMm)
        .DefaultIfEmpty(0)
        .Max();

    private static List<Node> GetNodes(List<Wall> walls) =>
        [.. walls.SelectMany(w => new[] { w.From, w.To }).Distinct()];

    private static Node FindNode(List<Node> nodes, Point position) => nodes.First(n => n.Position == position);

    private static int DistanceFromStart(Wall wall, Node node) =>
        Math.Abs(node.X - wall.From.X) + Math.Abs(node.Y - wall.From.Y);

    /// <summary>Следующий свободный номер, например W17 после шестнадцати стен. Сразу занимает его.</summary>
    private static string NextId(string prefix, HashSet<string> takenIds)
    {
        var number = takenIds.Count + 1;
        while (!takenIds.Add($"{prefix}{number}"))
            number++;
        return $"{prefix}{number}";
    }
}
