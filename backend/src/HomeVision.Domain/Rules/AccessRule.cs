using HomeVision.Domain.Planning;

namespace HomeVision.Domain.Rules;

/// <summary>П-04. В каждую комнату можно попасть от входа через двери.</summary>
public sealed class AccessRule : IPlanRule
{
    public string Code => "П-04";

    public IReadOnlyList<PlanViolation> Check(Plan plan, Brief brief) =>
        [.. PlanAreas.Calculate(plan).SelectMany(x =>
        {
            var reachable = RoomAccess.FindReachable(x.Floor, x.Areas, canPass: _ => true);
            return x.Floor.Rooms
                .Where(r => !reachable.Contains(r.Id))
                .Select(r => new PlanViolation(Code, $"{r.Name}: нельзя попасть от входа."));
        })];
}
