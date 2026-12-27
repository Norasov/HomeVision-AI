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
        var conflicts = new List<Conflict>();
        var required = brief.Rooms.Where(r => r.Required).ToList();

        var requiredMm2 = required.Sum(r => r.Count * (r.IsAreaAssumed ? r.MinAreaMm2 : Math.Max(r.MinAreaMm2, r.DesiredAreaMm2)));
        if (requiredMm2 > brief.AreaMm2)
        {
            conflicts.Add(new Conflict(
                "rooms_exceed_area",
                $"Обязательным комнатам нужно не меньше {ToM2(requiredMm2)} м² без учёта стен, а площадь квартиры {ToM2(brief.AreaMm2)} м².",
                ["apartment.totalAreaM2", "rooms"],
                RequiredMm2: requiredMm2,
                AvailableMm2: brief.AreaMm2));
        }

        var shortSideMm = Math.Min(brief.WidthMm, brief.LengthMm);
        if (required.MaxBy(r => r.MinWidthMm) is { } widest && widest.MinWidthMm > shortSideMm)
        {
            conflicts.Add(new Conflict(
                "apartment_too_narrow",
                $"{widest.Name} не может быть уже {widest.MinWidthMm} мм, а меньшая сторона квартиры {shortSideMm} мм.",
                ["apartment.widthMm", "apartment.lengthMm", "rooms"],
                RequiredMm: widest.MinWidthMm,
                AvailableMm: shortSideMm));
        }

        if (brief.WindowSides.Count == 0 && required.Find(r => r.NeedsWindow) is { } withWindow)
        {
            conflicts.Add(new Conflict(
                "no_window_sides",
                $"{withWindow.Name}: нужно окно, но окна не разрешены ни на одной стороне.",
                ["apartment.windowSides"]));
        }

        return conflicts;
    }

    private static string ToM2(long areaMm2) => (areaMm2 / 1_000_000m).ToString("0.##", NumberFormat);
}
