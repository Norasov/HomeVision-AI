using HomeVision.Domain.Geometry;
using HomeVision.Domain.Planning;

namespace HomeVision.Application.Generation;

/// <summary>Отбирает лучшие и различающиеся планы (шаг 8 раздела 7.3).</summary>
public static class VariantSelector
{
    private const long Million = 1_000_000;

    public static IReadOnlyList<Plan> Select(IEnumerable<Plan> plans, GenerationSettings settings)
    {
        // Сортировка устойчивая: при равенстве остаётся порядок кандидатов, и ответ не меняется (ПВ-01)
        var candidates = plans.Select(p => Candidate.Create(p, settings.InteriorDoorWidthMm)).OrderBy(c => c.Deviation).ToList();

        // Без желательной комнаты план показывается, только если ни один план с ней не получился
        var mostRooms = candidates.Select(c => c.Rooms.Count).DefaultIfEmpty().Max();
        candidates.RemoveAll(c => c.Rooms.Count < mostRooms);

        // Сначала лучшие планы с разными соседствами комнат, затем остальные
        var selected = new List<Candidate>();
        foreach (var candidate in candidates.DistinctBy(c => c.Neighbors).Concat(candidates))
        {
            if (selected.Count == settings.MaxVariants)
                break;
            if (!selected.Exists(s => s.IsAlmostSame(candidate, settings.MinCenterShiftMm)))
                selected.Add(candidate);
        }

        return [.. selected.Select(c => c.Plan)];
    }

    /// <summary>
    /// Neighbors — пары соседних комнат по типам. Соседи — это комнаты, между которыми поместится дверь:
    /// касание углом не делает план другим. Deviation — насколько доли площадей отличаются от желаемых,
    /// в миллионных долях.
    /// </summary>
    private sealed record Candidate(Plan Plan, List<(string Type, Point Center)> Rooms, string Neighbors, long Deviation)
    {
        public static Candidate Create(Plan plan, int minSharedWallMm)
        {
            var floors = plan.Floors.Select(f => (Floor: f, Areas: AreaCalculator.CalculateArea(f).Value)).ToList();
            var rooms = floors.SelectMany(x => x.Areas.Rooms).ToList();

            var neighbors = floors
                .SelectMany(x => x.Floor.Walls
                    .Where(w => w.LengthMm >= minSharedWallMm)
                    .Select(w => WallNeighbors.Find(x.Areas, w)))
                .Where(pair => pair is { First: not null, Second: not null })
                .Distinct()
                .Select(pair => string.CompareOrdinal(pair.First!.Type, pair.Second!.Type) < 0
                    ? $"{pair.First.Type}-{pair.Second.Type}"
                    : $"{pair.Second.Type}-{pair.First.Type}")
                .Order(StringComparer.Ordinal);

            var total = rooms.Sum(r => r.AreaMm2);
            var totalDesired = rooms.Sum(r => r.Room.DesiredAreaMm2);
            var deviation = rooms.Sum(r =>
                Math.Abs(r.AreaMm2 * Million / total - r.Room.DesiredAreaMm2 * Million / totalDesired));

            return new Candidate(plan, [.. rooms.Select(r => (r.Room.Type, GetCenter(r.Contour)))], string.Join(';', neighbors), deviation);
        }

        /// <summary>Комнаты сравниваются по типу: если две одинаковые спальни поменялись номерами, план тот же.</summary>
        public bool IsAlmostSame(Candidate other, int minShiftMm) =>
            Neighbors == other.Neighbors
            && Rooms.TrueForAll(room => other.Rooms.Exists(r =>
                r.Type == room.Type && GetSquaredDistance(r.Center, room.Center) < (long)minShiftMm * minShiftMm));

        private static Point GetCenter(Contour contour)
        {
            var (left, top, right, bottom) = contour.Bounds;
            return new Point((left + right) / 2, (top + bottom) / 2);
        }

        private static long GetSquaredDistance(Point a, Point b)
        {
            long dx = a.X - b.X, dy = a.Y - b.Y;
            return dx * dx + dy * dy;
        }
    }
}
