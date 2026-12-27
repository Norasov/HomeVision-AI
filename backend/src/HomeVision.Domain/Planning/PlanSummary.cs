using HomeVision.Domain.Geometry;

namespace HomeVision.Domain.Planning;

/// <summary>
/// Размеры и состав плана для поиска публикаций. Как и в анкете, у квартиры размеры внутренние,
/// а у дома — по наружным граням, площадь — сумма этажей.
/// </summary>
public sealed record PlanSummary(
    long TotalAreaMm2, int WidthMm, int LengthMm, int Floors, int Bedrooms, bool HasGarage, bool HasPool)
{
    public static PlanSummary Create(Plan plan)
    {
        var outlines = plan.Floors.Select(f => plan.Mode == PlanMode.House ? SiteGeometry.GetOutline(f) : GetInnerOutline(f)).ToList();
        var rooms = plan.Floors.SelectMany(f => f.Rooms);
        return new PlanSummary(
            outlines.Sum(o => o.AreaMm2),
            outlines[0].WidthMm,
            outlines[0].LengthMm,
            plan.Floors.Count,
            rooms.Count(r => r.Type is RoomCodes.Bedroom or RoomCodes.Children),
            HasObject(SiteObjectType.Garage),
            HasObject(SiteObjectType.Pool));

        bool HasObject(SiteObjectType type) => plan.Site?.Objects.Any(o => o.Type == type) == true;
    }

    private static Area GetInnerOutline(Floor floor)
    {
        var (left, top, right, bottom) = AreaCalculator.CalculateArea(floor).Value.Outline.Bounds;
        return new Area(left, top, right - left, bottom - top);
    }
}
