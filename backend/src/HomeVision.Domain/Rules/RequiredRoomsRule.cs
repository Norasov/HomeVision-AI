using HomeVision.Domain.Planning;

namespace HomeVision.Domain.Rules;

/// <summary>П-02. Есть все обязательные комнаты. Номер этажа проверяется только у дома, он появится на этапе 6.</summary>
public sealed class RequiredRoomsRule : IPlanRule
{
    public string Code => "П-02";

    public IReadOnlyList<PlanViolation> Check(Plan plan, Brief brief)
    {
        var rooms = plan.Floors.SelectMany(f => f.Rooms).ToList();

        // В анкете один тип может стоять в нескольких строках с разной площадью
        return [.. brief.Rooms
            .Where(r => r.Required)
            .GroupBy(r => r.Type)
            .Select(g => (g.First().Name, Needed: g.Sum(r => r.Count), Actual: rooms.Count(r => r.Type == g.Key)))
            .Where(x => x.Actual < x.Needed)
            .Select(x => new PlanViolation(Code, $"{x.Name}: нужно {x.Needed}, есть {x.Actual}."))];
    }
}
