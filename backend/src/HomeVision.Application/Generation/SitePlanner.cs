using HomeVision.Domain.Geometry;
using HomeVision.Domain.Planning;

namespace HomeVision.Application.Generation;

/// <summary>
/// Ставит дом и постройки на участок (шаг 2 раздела 7.3). Гараж и навес стоят рядом у боковой границы, перед ними въезд,
/// терраса примыкает к кухне, бассейн занимает свободное место, остальное достаётся саду. Дом стоит недалеко от улицы, сад — за ним.
/// Все расчёты идут на повёрнутом участке, где улица снизу.
/// </summary>
internal static class SitePlanner
{
    private const int StepMm = 500;
    private const int MinOpeningGapMm = 200;

    // Мест на большом участке тысячи. Они перемешаны, поэтому хватает части, а время кандидата ограничено
    private const int MaxPlaces = 300;

    /// <summary>Возвращает null, если дом или обязательный объект поставить некуда.</summary>
    public static Plan? TryPlace(Plan plan, Brief brief, SplitMix64 random, GenerationSettings settings)
    {
        var house = brief.House!;
        var floor = plan.Floors[0];
        var areas = AreaCalculator.CalculateArea(floor);
        if (!areas.IsValid || WallNeighbors.FindEntrance(floor, areas.Value) is not { } entrance)
            return null;

        // Дом поворачивается вместе с участком. Его координаты здесь — от угла наружных стен
        var outer = SiteGeometry.GetHouse(plan);
        var houseFrame = new StreetFrame(brief.EntranceSide, outer.WidthMm, outer.LengthMm);
        var frame = new StreetFrame(brief.EntranceSide, house.SiteWidthMm, house.SiteLengthMm);
        var door = ToHouseFrame(entrance);
        var terraces = house.Objects.Where(o => o.Type == SiteObjectType.Terrace)
            .SelectMany(o => FindTerraces(floor, areas.Value, settings).Select(d => (Door: d, Area: PlaceTerrace(ToHouseFrame(d), o))))
            .ToList();
        var pool = house.Objects.FirstOrDefault(o => o.Type == SiteObjectType.Pool);

        (Area House, List<SiteObject> Objects, Opening? TerraceDoor)? best = null;
        foreach (var (houseArea, parking) in GetPlaces())
        {
            var walkway = frame.GetWalkway(houseArea, door.Move(houseArea.X, houseArea.Y));
            if (parking.Exists(p => p.Area.Overlaps(houseArea) || (p.Type != SiteObjectType.Driveway && p.Area.Overlaps(walkway))))
                continue;

            var objects = parking.ToList();
            var taken = parking.Select(p => p.Area).Append(houseArea).Append(walkway).ToList();

            Opening? terraceDoor = null;
            foreach (var (candidateDoor, area) in terraces)
            {
                var place = area.Move(houseArea.X, houseArea.Y);
                if (!IsFree(place, taken))
                    continue;
                terraceDoor = candidateDoor;
                objects.Add(new SiteObject(SiteObjectType.Terrace, place));
                taken.Add(place);
                break;
            }

            if (pool is not null && FindPlace(pool, taken) is { } poolZone)
                objects.Add(new SiteObject(SiteObjectType.Pool, poolZone.Expand(-pool.MarginMm), pool.MarginMm));

            if (house.Objects.Any(o => o.Required && !objects.Exists(p => p.Type == o.Type)))
                continue;
            if (best is null || objects.Count > best.Value.Objects.Count)
                best = (houseArea, objects, terraceDoor);
            if (house.Objects.All(o => objects.Exists(p => p.Type == o.Type)))
                break;
        }

        if (best is not { } found)
            return null;
        if (found.TerraceDoor is not null)
            _ = floor.AddOpening(found.TerraceDoor).Value;

        var placed = frame.FromFrame(found.House);
        return plan with
        {
            HouseOffset = new Point(placed.X - outer.X, placed.Y - outer.Y),
            Site = new SitePlan(
                house.SiteWidthMm, house.SiteLengthMm, brief.EntranceSide,
                [.. found.Objects.Select(o => o with { Area = frame.FromFrame(o.Area) })],
                [.. house.Objects.Select(o => o.Type).Where(t => !found.Objects.Exists(p => p.Type == t))])
        };

        Area ToHouseFrame(Opening opening) =>
            houseFrame.ToFrame(SiteGeometry.GetOpening(floor, opening).Move(-outer.X, -outer.Y));

        bool IsFree(Area place, List<Area> taken) =>
            new Area(0, 0, frame.WidthMm, frame.LengthMm).Contains(place) && !taken.Exists(t => t.Overlaps(place));

        // Все сочетания места дома и гаража. Сначала с гаражом и навесом, затем без желательных.
        // Раньше идут места, где двор перед домом ближе к заданному (с точностью до метра), а среди них — где гараж
        // дальше от окон дома. Порядок равных мест случайный
        IEnumerable<(Area House, List<SiteObject> Parking)> GetPlaces()
        {
            var turned = houseFrame.ToFrame(new Area(0, 0, outer.WidthMm, outer.LengthMm));
            var maxX = frame.WidthMm - house.MarginMm - turned.WidthMm;
            var maxY = frame.LengthMm - house.MarginMm - turned.LengthMm;
            if (maxX < house.MarginMm || maxY < house.MarginMm)
                yield break;

            var houses = GetSteps(maxY)
                .SelectMany(y => new[] { house.MarginMm, (house.MarginMm + maxX) / 2, maxX }.Distinct().Select(x => turned.Move(x, y)))
                .ToList();
            foreach (var parking in GetParkingSets())
            {
                var places = parking.SelectMany(p => houses.Select(h => (h, p))).ToList();
                CandidateRooms.Shuffle(places, random);
                foreach (var place in places.Take(MaxPlaces)
                             .OrderBy(p => GetYardError(p.h) / 1000)
                             .ThenByDescending(p => GetGarageGap(p.h, p.p))
                             .ThenBy(p => GetYardError(p.h)))
                    yield return place;
            }
        }

        int GetYardError(Area placedHouse) => Math.Abs(frame.LengthMm - placedHouse.Bottom - settings.FrontYardMm);

        // Больше заданного расстояния не нужно: дальше все места равны
        int GetGarageGap(Area placedHouse, List<SiteObject> parking) => parking
            .Where(o => o.Type != SiteObjectType.Driveway)
            .Select(o => new[]
            {
                o.Area.X - placedHouse.Right, placedHouse.X - o.Area.Right,
                o.Area.Y - placedHouse.Bottom, placedHouse.Y - o.Area.Bottom
            }.Max())
            .Append(settings.GarageGapMm)
            .Min();

        IEnumerable<int> GetSteps(int max)
        {
            for (var value = house.MarginMm; value < max; value += StepMm)
                yield return value;
            yield return max;
        }

        // Наборы машиномест от полного к обязательному, у каждого — варианты положения
        IEnumerable<List<List<SiteObject>>> GetParkingSets()
        {
            var wanted = house.Objects.Where(o => o.Type is SiteObjectType.Garage or SiteObjectType.Canopy).ToList();
            return new[] { wanted }
                .Concat(wanted.Where(o => !o.Required).Select(o => wanted.Where(w => w != o).ToList()))
                .Append([.. wanted.Where(o => o.Required)])
                .DistinctBy(set => string.Join(',', set.Select(o => o.Type)))
                .Select(set => set.Count == 0 ? [[]] : PlaceParking(set));
        }

        List<List<SiteObject>> PlaceParking(List<SiteObjectRequest> set)
        {
            var blockWidthMm = set.Sum(o => o.WidthMm);
            var parkingLengthMm = set[0].LengthMm;
            var result = new List<List<SiteObject>>();

            // Въезд бывает длинным и узким или коротким и широким, но не меньше заданной площади
            var longMm = DivideUp(house.DrivewayMinAreaMm2, blockWidthMm);
            foreach (var depthMm in new[] { longMm, Math.Min(longMm, 4_000) }.Distinct())
            {
                var drivewayWidthMm = Math.Max(Math.Max(blockWidthMm, house.DrivewayMinWidthMm), DivideUp(house.DrivewayMinAreaMm2, depthMm));
                var parkingY = frame.LengthMm - depthMm - parkingLengthMm;
                if (parkingY < 0)
                    continue;

                foreach (var x in new[] { 0, house.MarginMm, frame.WidthMm - drivewayWidthMm, frame.WidthMm - drivewayWidthMm - house.MarginMm })
                {
                    if (x < 0 || x + drivewayWidthMm > frame.WidthMm)
                        continue;

                    var objects = new List<SiteObject>
                    {
                        new(SiteObjectType.Driveway, new Area(x, frame.LengthMm - depthMm, drivewayWidthMm, depthMm))
                    };

                    // Гараж прижат к ближней боковой границе, широкий въезд продолжается в сторону дома
                    var nextX = 2 * x < frame.WidthMm - drivewayWidthMm ? x : x + drivewayWidthMm - blockWidthMm;
                    foreach (var item in set)
                    {
                        objects.Add(new SiteObject(item.Type, new Area(nextX, parkingY, item.WidthMm, parkingLengthMm)));
                        nextX += item.WidthMm;
                    }

                    result.Add(objects);
                }
            }

            return result;
        }

        // Если свободное место есть, то есть и такое, где бассейн касается границы или другого объекта сверху и слева
        Area? FindPlace(SiteObjectRequest item, List<Area> taken)
        {
            var (widthMm, lengthMm) = (item.WidthMm + 2 * item.MarginMm, item.LengthMm + 2 * item.MarginMm);
            var places =
                from y in taken.Select(t => t.Bottom).Prepend(0).Order()
                from x in taken.Select(t => t.Right).Prepend(0).Order()
                from size in new[] { (widthMm, lengthMm), (lengthMm, widthMm) }
                select new Area(x, y, size.Item1, size.Item2);
            return places.Where(p => IsFree(p, taken)).Select(p => (Area?)p).FirstOrDefault();
        }

        // Терраса стоит вплотную к стене с дверью и не выходит за углы дома, если помещается
        Area PlaceTerrace(Area terraceDoor, SiteObjectRequest item)
        {
            var (houseWidth, houseLength) = (houseFrame.WidthMm, houseFrame.LengthMm);
            var alongX = Align(terraceDoor.X, terraceDoor.WidthMm, houseWidth);
            var alongY = Align(terraceDoor.Y, terraceDoor.LengthMm, houseLength);
            return terraceDoor switch
            {
                { Y: 0 } => new Area(alongX, -item.LengthMm, item.WidthMm, item.LengthMm),
                { X: 0 } => new Area(-item.LengthMm, alongY, item.LengthMm, item.WidthMm),
                _ when terraceDoor.Bottom == houseLength => new Area(alongX, houseLength, item.WidthMm, item.LengthMm),
                _ => new Area(houseWidth, alongY, item.LengthMm, item.WidthMm)
            };

            int Align(int doorStart, int doorWidth, int sideMm) =>
                Math.Max(0, Math.Min(doorStart + doorWidth / 2 - item.WidthMm / 2, sideMm - item.WidthMm));
        }
    }

    /// <summary>Двери на террасу, которые можно поставить в наружные стены кухни рядом с окнами.</summary>
    private static IEnumerable<Opening> FindTerraces(Floor floor, FloorAreas areas, GenerationSettings settings)
    {
        var walls = floor.Walls
            .Where(w => WallNeighbors.FindOuterSide(areas, w) is not null)
            .Where(w => WallNeighbors.Find(areas, w) is var (first, second) && RoomCodes.Kitchens.Contains((first ?? second)!.Type))
            .OrderByDescending(w => w.LengthMm);
        var number = floor.Openings.Count(o => o.Type == OpeningType.Door) + 1;
        foreach (var wall in walls)
        {
            var window = floor.Openings.FirstOrDefault(o => o.WallId == wall.Id);
            var freeMm = (window?.OffsetMm ?? wall.LengthMm - settings.ExternalWallMm / 2) - settings.ExternalWallMm / 2;
            if (freeMm < settings.InteriorDoorWidthMm + 2 * MinOpeningGapMm)
                continue;

            var offsetMm = settings.ExternalWallMm / 2 + (freeMm - settings.InteriorDoorWidthMm) / 2;
            yield return new Opening(
                $"D{number}", wall.Id, OpeningType.Door, offsetMm, settings.InteriorDoorWidthMm, settings.DoorHeightMm, SillMm: 0);
        }
    }

    /// <summary>Деление с округлением вверх до 10 мм.</summary>
    private static int DivideUp(long areaMm2, int sideMm) => (int)((areaMm2 + 10L * sideMm - 1) / (10L * sideMm) * 10);
}
