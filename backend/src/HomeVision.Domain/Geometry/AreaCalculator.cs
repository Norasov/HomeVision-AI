using HomeVision.Domain.Planning;

namespace HomeVision.Domain.Geometry;

/// <summary>Помещение и его внутренний контур.</summary>
public sealed record RoomArea(Room Room, Contour Contour)
{
    public long AreaMm2 => Contour.AreaMm2;
}

/// <summary>Площади этажа в мм². Outline — внутренний контур вдоль наружных стен.</summary>
public sealed record FloorAreas(IReadOnlyList<RoomArea> Rooms, Contour Outline)
{
    public long TotalMm2 => Outline.AreaMm2;

    public long RoomsMm2 => Rooms.Sum(r => r.AreaMm2);

    public long PartitionsMm2 => TotalMm2 - RoomsMm2;
}

/// <summary>Связывает помещения с областями по опорным точкам и считает площади (Г-14 — Г-16).</summary>
public static class AreaCalculator
{
    public static Result<FloorAreas> CalculateArea(Floor floor)
    {
        var found = RegionFinder.Find(floor.Walls);
        if (found.Violation is { } violation)
            return Result<FloorAreas>.Fail(violation.Code, violation.Message);

        var (regions, outline) = found.Value;

        foreach (var region in regions)
        {
            var inside = floor.Rooms.Where(r => region.Contains(r.Anchor)).ToList();
            if (inside.Count == 0)
                return Fail($"В области с углом ({region.Points[0].X}; {region.Points[0].Y}) нет помещения.");
            if (inside.Count > 1)
                return Fail($"В одной области находятся помещения {string.Join(", ", inside.Select(r => r.Id))}.");
        }

        var areas = new List<RoomArea>();
        foreach (var room in floor.Rooms)
        {
            var region = regions.FirstOrDefault(r => r.Contains(room.Anchor));
            if (region is null)
                return Fail($"Опорная точка помещения {room.Id} не лежит внутри замкнутой области.");
            areas.Add(new RoomArea(room, region));
        }

        return Result<FloorAreas>.Ok(new FloorAreas(areas, outline));

        static Result<FloorAreas> Fail(string message) => Result<FloorAreas>.Fail("Г-15", message);
    }
}
