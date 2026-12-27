using HomeVision.Domain.Planning;

namespace HomeVision.Domain.Rules;

/// <summary>П-04. В каждую комнату можно попасть от входа через двери и лестницу.</summary>
public sealed class AccessRule : IPlanRule
{
    public string Code => "П-04";

    public IReadOnlyList<PlanViolation> Check(Plan plan, Brief brief) =>
        [.. RoomAccess.FindUnreachable(plan, canPass: _ => true)
            .Select(r => new PlanViolation(Code, $"{r.Name}: нельзя попасть от входа."))];
}
