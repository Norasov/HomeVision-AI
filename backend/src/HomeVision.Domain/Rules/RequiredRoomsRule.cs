using HomeVision.Domain.Planning;

namespace HomeVision.Domain.Rules;

/// <summary>П-02. Есть все обязательные комнаты и постройки, каждая комната на нужном этаже.</summary>
public sealed class RequiredRoomsRule : IPlanRule
{
    public string Code => "П-02";

    public IReadOnlyList<PlanViolation> Check(Plan plan, Brief brief)
    {
        var rooms = plan.Floors.SelectMany(f => f.Rooms.Select(r => (Floor: f.Number, r.Type))).ToList();
        var violations = new List<PlanViolation>();

        // В анкете один тип может стоять в нескольких строках: с разной площадью или на разных этажах
        foreach (var type in brief.Rooms.Where(r => r.Required).GroupBy(r => r.Type))
        {
            Compare(type.First().Name, type.Sum(r => r.Count), rooms.Count(r => r.Type == type.Key));
            foreach (var floor in type.Where(r => r.Floor is not null).GroupBy(r => r.Floor))
            {
                Compare(
                    $"{type.First().Name}, этаж {floor.Key}", floor.Sum(r => r.Count),
                    rooms.Count(r => r.Type == type.Key && r.Floor == floor.Key));
            }
        }

        foreach (var request in brief.House?.Objects.Where(o => o.Required) ?? [])
            Compare(SiteObjectNames.Get(request.Type), 1, plan.Site?.Objects.Count(o => o.Type == request.Type) ?? 0);
        return violations;

        void Compare(string name, int needed, int actual)
        {
            if (actual < needed)
                violations.Add(new PlanViolation(Code, $"{name}: нужно {needed}, есть {actual}."));
        }
    }
}
