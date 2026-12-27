using HomeVision.Domain.Planning;

namespace HomeVision.Domain.Rules;

/// <summary>П-07. Лестница совпадает на обоих этажах.</summary>
public sealed class StairsRule : IPlanRule
{
    public string Code => "П-07";

    public IReadOnlyList<PlanViolation> Check(Plan plan, Brief brief)
    {
        if (brief.House is not { Floors: > 1 } house)
            return [];
        if (plan.Floors.Count != house.Floors)
            return [new PlanViolation(Code, $"Этажей нужно {house.Floors}, есть {plan.Floors.Count}.")];

        var places = PlanAreas.Calculate(plan)
            .Select(x => x.Areas.Rooms.Where(r => r.Room.Type == RoomCodes.Stairs).Select(r => r.Contour.Bounds).ToList())
            .ToList();
        return places.TrueForAll(p => p.Count == 1 && p[0] == places[0][0])
            ? []
            : [new PlanViolation(Code, "На каждом этаже нужна одна лестница, и все они должны стоять друг над другом.")];
    }
}
