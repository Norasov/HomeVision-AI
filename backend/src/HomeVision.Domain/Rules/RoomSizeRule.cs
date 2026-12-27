using HomeVision.Domain.Planning;

namespace HomeVision.Domain.Rules;

/// <summary>П-03. Площадь и ширина комнаты не меньше минимума её типа.</summary>
public sealed class RoomSizeRule : IPlanRule
{
    public string Code => "П-03";

    public IReadOnlyList<PlanViolation> Check(Plan plan, Brief brief)
    {
        var violations = new List<PlanViolation>();
        foreach (var room in PlanAreas.Calculate(plan).SelectMany(x => x.Areas.Rooms))
        {
            var minimum = brief.Rooms.FirstOrDefault(r => r.Type == room.Room.Type);
            if (minimum is null)
                continue;

            if (room.AreaMm2 < minimum.MinAreaMm2)
                violations.Add(new PlanViolation(Code, $"{room.Room.Name}: площадь меньше минимальной."));

            // shortcut: ширина берётся по описанному прямоугольнику, уточнить при появлении комнат сложной формы
            var (left, top, right, bottom) = room.Contour.Bounds;
            if (Math.Min(right - left, bottom - top) < minimum.MinWidthMm)
                violations.Add(new PlanViolation(Code, $"{room.Room.Name}: ширина меньше {minimum.MinWidthMm} мм."));
        }

        return violations;
    }
}
