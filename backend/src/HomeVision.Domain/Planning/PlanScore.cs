using HomeVision.Domain.Geometry;

namespace HomeVision.Domain.Planning;

/// <summary>
/// Удобство плана в баллах, вместе 100. По нему из правильных планов выбираются лучшие (шаг 8 раздела 7.3 ТЗ).
/// План с низким баллом не ошибка: ошибки находят проверки П-01 — П-09.
/// </summary>
public sealed record PlanScore(int Doors, int Light, int Sun, int Proportions, int Pipes, int Areas, int Corridors)
{
    /// <summary>Короче этого общая стена почти не видна, и комнаты не считаются соседними.</summary>
    private const int MinSharedWallMm = 800;

    /// <summary>Насколько санузел может заходить на чужую комнату этажом ниже.</summary>
    private const int MaxOverlapMm = 300;

    /// <summary>Во сколько раз пол может быть больше окон, чтобы в комнате хватало света.</summary>
    public const int FloorToWindow = 8;

    private const long Million = 1_000_000;

    private static readonly string[] Bedrooms = [RoomCodes.Bedroom, RoomCodes.Children];
    private static readonly string[] Bathrooms = [RoomCodes.Bathroom, RoomCodes.Toilet];
    private static readonly string[] Passages = [RoomCodes.Hallway, RoomCodes.Hall, RoomCodes.Corridor];

    public int Total => Doors + Light + Sun + Proportions + Pipes + Areas + Corridors;

    public static PlanScore Create(Plan plan)
    {
        var floors = plan.Floors.Select(f => new FloorView(f, AreaCalculator.CalculateArea(f).Value)).ToList();
        var rooms = floors.SelectMany(f => f.Areas.Rooms).ToList();
        return new PlanScore(
            ScoreDoors(floors), ScoreLight(floors), ScoreSun(plan, floors), ScoreProportions(rooms), ScorePipes(floors),
            ScoreAreas(rooms), ScoreCorridors(rooms));
    }

    /// <summary>20 баллов — доля спален с дверью в прихожую или холл, ещё 5 — если туда же выходит хотя бы один санузел.</summary>
    private static int ScoreDoors(List<FloorView> floors)
    {
        var bedrooms = CountRooms(floors, Bedrooms.Contains);
        var bathrooms = CountRooms(floors, Bathrooms.Contains);
        return GetPoints(20, bedrooms.ToPassage, bedrooms.All)
            + GetPoints(5, Math.Min(bathrooms.ToPassage, 1), Math.Min(bathrooms.All, 1));

        static (int ToPassage, int All) CountRooms(List<FloorView> floors, Func<string, bool> isType)
        {
            var rooms = floors.SelectMany(f => f.Floor.Rooms.Where(r => isType(r.Type)).Select(r => (Floor: f, Room: r))).ToList();
            return (rooms.Count(x => x.Floor.GetRoomsBehindDoors(x.Room).Any(r => Passages.Contains(r.Type))), rooms.Count);
        }
    }

    /// <summary>В жилых комнатах и кухне окна должны быть не меньше 1/8 пола. Большая комната важнее маленькой.</summary>
    private static int ScoreLight(List<FloorView> floors)
    {
        var rooms = floors
            .SelectMany(f => f.Areas.Rooms
                .Where(r => RoomCodes.Common.Contains(r.Room.Type) || Bedrooms.Contains(r.Room.Type))
                .Select(r => (r.AreaMm2, LitMm2: Math.Min(r.AreaMm2, FloorToWindow * f.GetWindowsMm2(r.Room)))))
            .ToList();
        return GetPoints(5, rooms.Sum(r => r.LitMm2), rooms.Sum(r => r.AreaMm2));
    }

    /// <summary>
    /// Утром солнце на востоке, днём на юге. Баллы — доля спален с окном на восток, гостиных с окном на юг и террас к югу от дома.
    /// </summary>
    private static int ScoreSun(Plan plan, List<FloorView> floors)
    {
        var isSunny = new List<bool>();
        foreach (var floor in floors)
        {
            foreach (var room in floor.Floor.Rooms)
            {
                if (Bedrooms.Contains(room.Type))
                    isSunny.Add(floor.GetWindowSides(room).Contains(Side.East));
                else if (room.Type is RoomCodes.Living or RoomCodes.KitchenLiving)
                    isSunny.Add(floor.GetWindowSides(room).Contains(Side.South));
            }
        }

        if (plan.Site?.Objects.FirstOrDefault(o => o.Type == SiteObjectType.Terrace) is { } terrace)
            isSunny.Add(terrace.Area.Y >= SiteGeometry.GetHouse(plan).Bottom);
        return GetPoints(10, isSunny.Count(x => x), isSunny.Count);
    }

    /// <summary>Комната 1,5:1 и короче получает всё, 2,5:1 и длиннее — ничего.</summary>
    private static int ScoreProportions(List<RoomArea> all)
    {
        var rooms = all.Where(r => r.Room.Type != RoomCodes.Stairs && !Passages.Contains(r.Room.Type)).ToList();
        return GetPoints(15, rooms.Sum(GetGoodMm2), rooms.Sum(r => r.AreaMm2));

        static long GetGoodMm2(RoomArea room)
        {
            var place = GetPlace(room);
            long shortMm = Math.Min(place.WidthMm, place.LengthMm), longMm = Math.Max(place.WidthMm, place.LengthMm);
            return room.AreaMm2 * Math.Clamp(5 * shortMm - 2 * longMm, 0, 2 * shortMm) / (2 * shortMm);
        }
    }

    /// <summary>
    /// Санузлу и туалету нужны общие трубы. Внизу рядом должна быть кухня или другой санузел, наверху под ним — санузел.
    /// Над спальней или гостиной баллов нет, над остальными комнатами — половина.
    /// </summary>
    private static int ScorePipes(List<FloorView> floors)
    {
        var halves = floors.SelectMany((floor, i) => floor.Areas.Rooms
            .Where(r => Bathrooms.Contains(r.Room.Type))
            .Select(r => i == 0 ? GetHalvesNearby(floor, r.Room) : GetHalvesAbove(floors[i - 1], r)))
            .ToList();
        return GetPoints(15, halves.Sum(), 2 * halves.Count);

        static int GetHalvesNearby(FloorView floor, Room bathroom) =>
            floor.GetNeighbors(bathroom).Any(r => Bathrooms.Contains(r.Type) || RoomCodes.Kitchens.Contains(r.Type)) ? 2 : 0;

        static int GetHalvesAbove(FloorView below, RoomArea bathroom)
        {
            var place = GetPlace(bathroom).Expand(-MaxOverlapMm);
            var types = below.Areas.Rooms.Where(r => GetPlace(r).Overlaps(place)).Select(r => r.Room.Type).ToList();
            if (types.Exists(Bathrooms.Contains))
                return 2;
            return types.Exists(t => t == RoomCodes.Living || Bedrooms.Contains(t)) ? 0 : 1;
        }
    }

    /// <summary>Сравниваются доли комнат в общей площади. Если отклонения вместе дают 40 % и больше, баллов нет.</summary>
    private static int ScoreAreas(List<RoomArea> rooms)
    {
        const long MaxDeviation = 400_000;    // в миллионных долях
        var total = rooms.Sum(r => r.AreaMm2);
        var desired = rooms.Sum(r => r.Room.DesiredAreaMm2);
        var deviation = desired == 0
            ? 0
            : rooms.Sum(r => Math.Abs(r.AreaMm2 * Million / total - r.Room.DesiredAreaMm2 * Million / desired));
        return GetPoints(20, Math.Max(0, MaxDeviation - deviation), MaxDeviation);
    }

    /// <summary>До 10 % площади под прихожую и коридоры — все баллы, 20 % и больше — ничего.</summary>
    private static int ScoreCorridors(List<RoomArea> rooms)
    {
        var total = rooms.Sum(r => r.AreaMm2);
        var passages = rooms.Where(r => Passages.Contains(r.Room.Type)).Sum(r => r.AreaMm2);
        return GetPoints(10, Math.Clamp(2 * total - 10 * passages, 0, total), total);
    }

    /// <summary>Доля от максимума с округлением до целого балла. Если оценивать нечего, баллы не снимаются.</summary>
    private static int GetPoints(int max, long part, long whole) =>
        whole == 0 ? max : (int)((max * part + whole / 2) / whole);

    private static Area GetPlace(RoomArea room)
    {
        var (left, top, right, bottom) = room.Contour.Bounds;
        return new Area(left, top, right - left, bottom - top);
    }

    /// <summary>Этаж вместе с тем, какие помещения стоят по сторонам каждой стены.</summary>
    private sealed class FloorView(Floor floor, FloorAreas areas)
    {
        private readonly Dictionary<string, (Room? First, Room? Second)> _sides =
            floor.Walls.ToDictionary(w => w.Id, w => WallNeighbors.Find(areas, w));

        public Floor Floor => floor;

        public FloorAreas Areas => areas;

        public IEnumerable<Room> GetNeighbors(Room room) =>
            floor.Walls.Where(w => w.LengthMm >= MinSharedWallMm).Select(w => GetOtherSide(w.Id, room)).OfType<Room>();

        public IEnumerable<Room> GetRoomsBehindDoors(Room room) =>
            floor.Openings.Where(o => o.Type == OpeningType.Door).Select(o => GetOtherSide(o.WallId, room)).OfType<Room>();

        public long GetWindowsMm2(Room room) => GetWindows(room).Sum(o => (long)o.WidthMm * o.HeightMm);

        public IEnumerable<Side?> GetWindowSides(Room room) =>
            GetWindows(room).Select(o => WallNeighbors.FindOuterSide(areas, floor.Walls.First(w => w.Id == o.WallId)));

        private IEnumerable<Opening> GetWindows(Room room) => floor.Openings
            .Where(o => o.Type == OpeningType.Window && (_sides[o.WallId].First == room || _sides[o.WallId].Second == room));

        private Room? GetOtherSide(string wallId, Room room)
        {
            var (first, second) = _sides[wallId];
            return first == room ? second : second == room ? first : null;
        }
    }
}
