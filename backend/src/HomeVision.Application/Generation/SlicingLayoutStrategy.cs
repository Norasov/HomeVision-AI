using HomeVision.Domain.Planning;
using static HomeVision.Application.Generation.LayoutNode;

namespace HomeVision.Application.Generation;

/// <summary>
/// Планировка дома: прямоугольник делится горизонтальными и вертикальными линиями на зоны вокруг прихожей и лестницы,
/// а зоны — на комнаты. Зоны общие для обоих этажей, комнаты в них свои. Случайно выбираются набор зон,
/// комнаты в каждой зоне, их порядок и размеры. Схема рисуется со входом снизу.
/// </summary>
public sealed class SlicingLayoutStrategy : ILayoutStrategy
{
    /// <summary>Большинство случайных схем не помещается в дом. Это видно сразу, поэтому у кандидата несколько попыток.</summary>
    private const int LayoutTries = 20;

    /// <summary>Место относительно прихожей. Left и Right доходят до стены с входом, Back — до задней стены.</summary>
    private enum Zone
    {
        Left,
        Right,
        Back,
        BehindStairs
    }

    public bool CanHandle(Brief brief) => brief.House is not null;

    public Plan? TryBuild(Brief brief, long candidateSeed, GenerationSettings settings)
    {
        var random = new SplitMix64(candidateSeed);
        for (var i = 0; i < LayoutTries; i++)
        {
            var floors = SplitByFloors(CandidateRooms.Create(brief, random), brief.House!.Floors, random);
            if (CreateLayout(floors, random) is { } layout
                && PlanBuilder.Build(layout, brief, isMirrored: random.Next(2) == 1, settings) is { } plan)
            {
                return SitePlanner.TryPlace(plan, brief, random, settings);
            }
        }

        return null;
    }

    /// <summary>Комната без этажа попадает туда, где сейчас меньше занято. Порядок таких комнат случайный.</summary>
    private static List<List<RoomNode>> SplitByFloors(List<RoomNode> rooms, int count, SplitMix64 random)
    {
        var floors = Enumerable.Range(1, count).Select(number => rooms.Where(r => r.Floor == number).ToList()).ToList();
        var free = rooms.Where(r => r.Floor is null).ToList();
        CandidateRooms.Shuffle(free, random);
        foreach (var room in free)
            floors.MinBy(f => f.Sum(r => r.Room.DesiredAreaMm2))!.Add(room);
        return floors;
    }

    private static LayoutNode? CreateLayout(List<List<RoomNode>> floors, SplitMix64 random)
    {
        var center = Stack(floors.Select((f, i) => TakeFirst(f, i == 0 ? RoomCodes.Hallway : RoomCodes.Hall)));
        var stairs = floors.Count > 1
            ? Stack(floors.Select(f => TakeFirst(f, RoomCodes.Stairs) with { Weight = 0 }))    // всё лишнее место — комнатам
            : null;

        // Лестница стоит либо за прихожей, либо сбоку от неё
        var isStairsBehind = stairs is not null && random.Next(2) == 0;
        var zones = Enum.GetValues<Zone>()
            .Where(z => (z != Zone.BehindStairs || (stairs is not null && !isStairsBehind)) && random.Next(3) > 0)
            .ToList();
        if (zones.Count == 0)
            return null;

        var roomsByFloor = new List<ILookup<Zone, RoomNode>>();
        foreach (var rooms in floors)
        {
            if (SplitByZones(rooms, zones, random) is not { } byZone)
                return null;
            roomsByFloor.Add(byZone);
        }

        return Rows(
            Fill(Zone.Back),
            isStairsBehind
                ? Columns(Fill(Zone.Left), Rows(stairs, center), Fill(Zone.Right))
                : Columns(Rows(Fill(Zone.BehindStairs), stairs, Fill(Zone.Left)), center, Fill(Zone.Right)));

        LayoutNode? Fill(Zone zone) => zones.Contains(zone)
            ? Stack(roomsByFloor.Select(byZone => Arrange([.. byZone[zone]], zone, random)))
            : null;

        static StackNode Stack(IEnumerable<LayoutNode> parts) => new([.. parts]);

        static RoomNode TakeFirst(List<RoomNode> rooms, string type)
        {
            var room = rooms.First(r => r.Room.Type == type);
            rooms.Remove(room);
            return room;
        }
    }

    /// <summary>
    /// Раскладывает комнаты по зонам случайно, но сначала по одной в каждую: место без комнаты нарушило бы Г-15.
    /// Возвращает null, если заполнить все зоны нельзя.
    /// </summary>
    private static ILookup<Zone, RoomNode>? SplitByZones(List<RoomNode> rooms, List<Zone> zones, SplitMix64 random)
    {
        // Гостиная стоит у входа (приложение Б), поэтому выбирает место первой и только рядом с входной дверью
        var nearEntrance = zones.Where(z => z is Zone.Left or Zone.Right).ToList();
        if (nearEntrance.Count == 0 && rooms.Exists(IsLiving))
            return null;

        CandidateRooms.Shuffle(rooms, random);
        var empty = zones.ToList();
        var places = new List<(Zone Zone, RoomNode Room)>();
        foreach (var room in rooms.OrderByDescending(IsLiving))
        {
            var allowed = empty.Count > 0 ? empty : zones;
            if (IsLiving(room))
                allowed = nearEntrance;

            var zone = allowed[random.Next(allowed.Count)];
            empty.Remove(zone);
            places.Add((zone, room));
        }

        return empty.Count > 0 ? null : places.ToLookup(p => p.Zone, p => p.Room);
    }

    /// <summary>Комнаты зоны идут в ряд, а две соседние иногда делят одно место поперёк ряда.</summary>
    private static LayoutNode Arrange(List<RoomNode> rooms, Zone zone, SplitMix64 random)
    {
        var isColumns = zone == Zone.Back;

        // Последняя комната боковой зоны — ближайшая к входу
        var parts = rooms.OrderBy(IsLiving).ToList<LayoutNode>();
        if (parts.Count > 1 && random.Next(2) == 0)
        {
            var index = random.Next(parts.Count - 1);
            var (first, second) = (parts[index], parts[index + 1]);

            // Гостиной нужна дверь из прихожей, а прихожая от правой зоны слева
            if (zone == Zone.Right && second is RoomNode room && IsLiving(room))
                (first, second) = (second, first);
            parts[index] = (isColumns ? Rows(first, second) : Columns(first, second))!;
            parts.RemoveAt(index + 1);
        }

        return (isColumns ? Columns(parts) : Rows(parts))!;
    }

    private static bool IsLiving(RoomNode node) => node.Room.Type == RoomCodes.Living;
}
