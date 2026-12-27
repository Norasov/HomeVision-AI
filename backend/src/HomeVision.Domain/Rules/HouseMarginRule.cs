using HomeVision.Domain.Geometry;
using HomeVision.Domain.Planning;

namespace HomeVision.Domain.Rules;

/// <summary>П-09. Дом помещается на участке по ширине и глубине с учётом отступов.</summary>
public sealed class HouseMarginRule : IPlanRule
{
    public string Code => "П-09";

    public IReadOnlyList<PlanViolation> Check(Plan plan, Brief brief)
    {
        if (brief.House is not { } house)
            return [];

        var allowed = new Area(0, 0, house.SiteWidthMm, house.SiteLengthMm).Expand(-house.MarginMm);
        return allowed.Contains(SiteGeometry.GetHouse(plan))
            ? []
            : [new PlanViolation(Code, $"Дом стоит ближе {house.MarginMm} мм к границе участка.")];
    }
}
