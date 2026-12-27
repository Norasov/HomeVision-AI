using HomeVision.Domain.Geometry;
using HomeVision.Domain.Planning;

namespace HomeVision.Domain.Rules;

/// <summary>
/// П-01. Комнаты и постройки не пересекаются и не выходят за границы. Комнаты не пересекаются, если у каждой
/// замкнутой области ровно одно помещение, это проверяет AreaCalculator.
/// </summary>
public sealed class BoundsRule : IPlanRule
{
    public string Code => "П-01";

    public IReadOnlyList<PlanViolation> Check(Plan plan, Brief brief)
    {
        var violations = new List<PlanViolation>();
        foreach (var floor in plan.Floors)
        {
            var areas = AreaCalculator.CalculateArea(floor);
            if (areas.Violation is { } violation)
            {
                violations.Add(new PlanViolation(Code, violation.Message));
                continue;
            }

            // Размеры квартиры в анкете внутренние, а дома — по наружным граням
            var wallsMm = brief.House is null ? 0 : 2 * floor.Walls.First(w => w.IsExternal).ThicknessMm;
            var (left, top, right, bottom) = areas.Value.Outline.Bounds;
            if (left < 0 || top < 0 || right > brief.WidthMm - wallsMm || bottom > brief.LengthMm - wallsMm)
                violations.Add(new PlanViolation(Code, $"Этаж {floor.Number} выходит за границы {brief.WidthMm} × {brief.LengthMm} мм."));
        }

        if (plan.Site is { } site)
            violations.AddRange(CheckSite(plan, site));
        return violations;
    }

    private IEnumerable<PlanViolation> CheckSite(Plan plan, SitePlan site)
    {
        var border = new Area(0, 0, site.WidthMm, site.LengthMm);
        var taken = new List<(string Name, Area Zone)> { ("дом", SiteGeometry.GetHouse(plan)) };
        foreach (var item in site.Objects)
        {
            var name = SiteObjectNames.Get(item.Type);
            if (!border.Contains(item.Zone))
                yield return new PlanViolation(Code, $"Объект «{name}» выходит за границу участка.");
            foreach (var other in taken.Where(t => t.Zone.Overlaps(item.Zone)))
                yield return new PlanViolation(Code, $"Объекты «{name}» и «{other.Name}» пересекаются.");
            taken.Add((name, item.Zone));
        }
    }
}
