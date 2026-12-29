using System.Globalization;
using HomeVision.Domain.Planning;

namespace HomeVision.Application.Generation;

/// <summary>
/// Ищет противоречия, которые доказываются расчётом ещё до перебора (шаг 1 раздела 7.3).
/// Площадь, которую человек не указал, учитывается по минимуму: её сервер может уменьшить сам.
/// </summary>
public static class ConflictFinder
{
    private static readonly NumberFormatInfo NumberFormat = new() { NumberDecimalSeparator = "," };

    public static IReadOnlyList<Conflict> Find(Brief brief)
    {
        var required = brief.Rooms.Where(r => r.Required).ToList();
        return brief.House is { } house
            ? [.. FindInHouse(brief, house, required), .. FindOnSite(brief, house)]
            : [.. FindInApartment(brief, required)];
    }

    private static IEnumerable<Conflict> FindInApartment(Brief brief, List<RoomRequest> required)
    {
        if (CheckArea(required, brief.AreaMm2, "площадь квартиры", "", ["apartment.totalAreaM2", "rooms"]) is { } tooLarge)
            yield return tooLarge;

        if (CheckWidth(brief, required, "квартиры", "apartment") is { } tooNarrow)
            yield return tooNarrow;

        var withWindows = required.Where(r => r.NeedsWindow).ToList();
        if (brief.WindowSides.Count == 0 && withWindows.Count > 0)
        {
            yield return new Conflict(
                "no_window_sides",
                $"{withWindows[0].Name}: нужно окно, но окна не разрешены ни на одной стороне.",
                ["apartment.windowSides"]);
            yield break;
        }

        // Каждая комната занимает у стены с окнами не меньше своей ширины, соседей на одной стороне делит перегородка
        var partitions = Math.Max(0, withWindows.Sum(r => r.Count) - brief.WindowSides.Count);
        var neededMm = withWindows.Sum(r => r.Count * r.MinWidthMm) + partitions * Wall.DefaultPartitionThicknessMm;
        var availableMm = brief.WindowSides.Sum(s => s is Side.North or Side.South ? brief.WidthMm : brief.LengthMm);
        if (neededMm > availableMm)
        {
            yield return new Conflict(
                "window_sides_too_short",
                $"Комнатам с окнами нужно не меньше {ToM(neededMm)} м наружной стены, а на сторонах с окнами {ToM(availableMm)} м.",
                ["apartment.windowSides", "rooms"],
                RequiredMm: neededMm,
                AvailableMm: availableMm);
        }
    }

    private static IEnumerable<Conflict> FindInHouse(Brief brief, HouseBrief house, List<RoomRequest> required)
    {
        string[] canChange = brief.IsAssumed
            ? ["house.totalAreaM2", "house.floors", "rooms"]
            : ["house.widthMm", "house.lengthMm", "house.floors", "rooms"];

        // Сначала комнаты с известным этажом. Если каждый этаж выдерживает свои, складываются все комнаты дома
        var floors = Enumerable.Range(1, house.Floors)
            .Select(floor => CheckArea(
                required.Where(r => r.Floor == floor), brief.AreaMm2, "площадь этажа", $" на этаже {floor}", canChange))
            .OfType<Conflict>()
            .ToList();
        foreach (var conflict in floors)
            yield return conflict;
        if (floors.Count == 0
            && CheckArea(required, brief.AreaMm2 * house.Floors, "площадь всех этажей", "", canChange) is { } tooLarge)
        {
            yield return tooLarge;
        }

        if (CheckWidth(brief, required, "дома", "house") is { } tooNarrow)
            yield return tooNarrow;
    }

    private static IEnumerable<Conflict> FindOnSite(Brief brief, HouseBrief house)
    {
        if (CheckSide("house_wider_than_site", "шириной", brief.WidthMm, house.SiteWidthMm, "house.widthMm") is { } tooWide)
            yield return tooWide;
        if (CheckSide("house_longer_than_site", "глубиной", brief.LengthMm, house.SiteLengthMm, "house.lengthMm") is { } tooLong)
            yield return tooLong;

        // Объект можно повернуть, поэтому сравниваются отдельно короткие и длинные стороны
        var siteSides = (Short: Math.Min(house.SiteWidthMm, house.SiteLengthMm), Long: Math.Max(house.SiteWidthMm, house.SiteLengthMm));
        var required = house.Objects.Where(o => o.Required).ToList();
        foreach (var item in required)
        {
            var (widthMm, lengthMm) = (item.WidthMm + 2 * item.MarginMm, item.LengthMm + 2 * item.MarginMm);
            var isTooWide = Math.Min(widthMm, lengthMm) > siteSides.Short;
            if (!isTooWide && Math.Max(widthMm, lengthMm) <= siteSides.Long)
                continue;

            var (neededMm, availableMm) = isTooWide
                ? (Math.Min(widthMm, lengthMm), siteSides.Short)
                : (Math.Max(widthMm, lengthMm), siteSides.Long);
            yield return new Conflict(
                "object_wider_than_site",
                $"Объекту «{GetName(item)}» нужно {ToM(neededMm)} м, а сторона участка {ToM(availableMm)} м.",
                ["site", "outdoor"],
                RequiredMm: neededMm,
                AvailableMm: availableMm);
        }

        var areas = required.Select(o => (Name: GetName(o), o.AreaMm2)).Prepend((Name: "дом", brief.AreaMm2)).ToList();
        if (required.Exists(o => o.Type is SiteObjectType.Garage or SiteObjectType.Canopy))
            areas.Add((SiteObjectNames.Get(SiteObjectType.Driveway), house.DrivewayMinAreaMm2));
        var requiredMm2 = areas.Sum(a => a.AreaMm2);
        if (requiredMm2 > house.SiteAreaMm2)
        {
            yield return new Conflict(
                "objects_exceed_site",
                $"Обязательным объектам нужно {ToM2(requiredMm2)} м² ({string.Join(", ", areas.Select(a => $"{a.Name} {ToM2(a.AreaMm2)}"))}), "
                    + $"а площадь участка {ToM2(house.SiteAreaMm2)} м².",
                ["site", "house", "outdoor"],
                RequiredMm2: requiredMm2,
                AvailableMm2: house.SiteAreaMm2);
        }

        Conflict? CheckSide(string code, string side, int houseMm, int siteMm, string field)
        {
            var neededMm = houseMm + 2 * house.MarginMm;
            return neededMm <= siteMm ? null : new Conflict(
                code,
                $"Дом {side} {ToM(houseMm)} м с отступами по {ToM(house.MarginMm)} м не помещается на участке {side} {ToM(siteMm)} м.",
                [brief.IsAssumed ? "house.totalAreaM2" : field, "house.floors"],
                RequiredMm: neededMm,
                AvailableMm: siteMm);
        }

        static string GetName(SiteObjectRequest item) =>
            SiteObjectNames.Get(item.Type) + (item.MarginMm > 0 ? " с проходом" : "");
    }

    private static Conflict? CheckArea(
        IEnumerable<RoomRequest> rooms, long availableMm2, string availableName, string place, string[] canChange)
    {
        var requiredMm2 = rooms.Sum(r => r.Count * (r.IsAreaAssumed ? r.MinAreaMm2 : Math.Max(r.MinAreaMm2, r.DesiredAreaMm2)));
        return requiredMm2 <= availableMm2 ? null : new Conflict(
            "rooms_exceed_area",
            $"Обязательным комнатам{place} нужно не меньше {ToM2(requiredMm2)} м² без учёта стен, а {availableName} {ToM2(availableMm2)} м².",
            canChange,
            RequiredMm2: requiredMm2,
            AvailableMm2: availableMm2);
    }

    private static Conflict? CheckWidth(Brief brief, List<RoomRequest> required, string owner, string field)
    {
        var shortSideMm = Math.Min(brief.WidthMm, brief.LengthMm);
        return required.MaxBy(r => r.MinWidthMm) is { } widest && widest.MinWidthMm > shortSideMm
            ? new Conflict(
                $"{field}_too_narrow",
                $"{widest.Name} не может быть уже {ToM(widest.MinWidthMm)} м, а меньшая сторона {owner} {ToM(shortSideMm)} м.",
                [$"{field}.widthMm", $"{field}.lengthMm", "rooms"],
                RequiredMm: widest.MinWidthMm,
                AvailableMm: shortSideMm)
            : null;
    }

    private static string ToM2(long areaMm2) => (areaMm2 / 1_000_000m).ToString("0.##", NumberFormat);

    private static string ToM(int lengthMm) => (lengthMm / 1000m).ToString("0.###", NumberFormat);
}
