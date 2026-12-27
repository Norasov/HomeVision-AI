using HomeVision.Domain.Geometry;
using HomeVision.Domain.Planning;

namespace HomeVision.Domain.Rules;

/// <summary>
/// П-01. Комнаты не пересекаются и не выходят за границы. Пересечений нет, если у каждой замкнутой области
/// ровно одно помещение, это проверяет AreaCalculator.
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

            var (left, top, right, bottom) = areas.Value.Outline.Bounds;
            if (left < 0 || top < 0 || right > brief.WidthMm || bottom > brief.LengthMm)
                violations.Add(new PlanViolation(Code, $"Этаж {floor.Number} выходит за границы {brief.WidthMm} × {brief.LengthMm} мм."));
        }

        return violations;
    }
}
