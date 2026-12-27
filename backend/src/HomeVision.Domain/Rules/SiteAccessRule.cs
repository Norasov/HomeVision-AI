using HomeVision.Domain.Geometry;
using HomeVision.Domain.Planning;

namespace HomeVision.Domain.Rules;

/// <summary>П-08. Со стороны въезда можно проехать к гаражу и навесу и пройти к дому.</summary>
public sealed class SiteAccessRule : IPlanRule
{
    public string Code => "П-08";

    public IReadOnlyList<PlanViolation> Check(Plan plan, Brief brief)
    {
        if (brief.House is not { } house || plan.Site is not { } site)
            return [];

        // Дальше улица всегда снизу
        var frame = new StreetFrame(site.EntranceSide, site.WidthMm, site.LengthMm);
        var driveway = site.Objects
            .Where(o => o.Type == SiteObjectType.Driveway)
            .Select(o => frame.ToFrame(o.Area))
            .FirstOrDefault(a => a.Bottom == frame.LengthMm && a.WidthMm >= house.DrivewayMinWidthMm);

        var violations = site.Objects
            .Where(o => o.Type is SiteObjectType.Garage or SiteObjectType.Canopy)
            .Select(o => (o.Type, Area: frame.ToFrame(o.Area)))
            .Where(o => o.Area.Bottom != driveway.Y || o.Area.X < driveway.X || o.Area.Right > driveway.Right)
            .Select(o => new PlanViolation(Code, $"{SiteObjectNames.Get(o.Type)}: нельзя проехать с улицы."))
            .ToList();

        if (!CanWalkToHouse(plan, site, frame))
            violations.Add(new PlanViolation(Code, "От улицы нельзя пройти к входу в дом."));
        return violations;
    }

    private static bool CanWalkToHouse(Plan plan, SitePlan site, StreetFrame frame)
    {
        var floor = plan.Floors[0];
        var areas = AreaCalculator.CalculateArea(floor);
        if (!areas.IsValid || WallNeighbors.FindEntrance(floor, areas.Value) is not { } entrance)
            return false;

        var offset = plan.HouseOffset ?? default;
        var walkway = frame.GetWalkway(
            frame.ToFrame(SiteGeometry.GetHouse(plan)),
            frame.ToFrame(SiteGeometry.GetOpening(floor, entrance).Move(offset.X, offset.Y)));
        return site.Objects
            .Where(o => o.Type != SiteObjectType.Driveway)
            .All(o => !frame.ToFrame(o.Zone).Overlaps(walkway));
    }
}
