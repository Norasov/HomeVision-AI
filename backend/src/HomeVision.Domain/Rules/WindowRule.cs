using HomeVision.Domain.Geometry;
using HomeVision.Domain.Planning;

namespace HomeVision.Domain.Rules;

/// <summary>П-06. У жилых комнат, кухни и котельной есть окно на наружной стене, в квартире — только на разрешённых сторонах.</summary>
public sealed class WindowRule : IPlanRule
{
    public string Code => "П-06";

    public IReadOnlyList<PlanViolation> Check(Plan plan, Brief brief)
    {
        var typesWithWindow = brief.Rooms.Where(r => r.NeedsWindow).Select(r => r.Type).ToHashSet();
        var violations = new List<PlanViolation>();

        foreach (var (floor, areas) in PlanAreas.Calculate(plan))
        {
            var roomsWithWindow = new HashSet<string>();
            foreach (var window in floor.Openings.Where(o => o.Type == OpeningType.Window))
            {
                var wall = floor.Walls.First(w => w.Id == window.WallId);
                if (WallNeighbors.FindOuterSide(areas, wall) is not { } side)
                {
                    violations.Add(new PlanViolation(Code, $"Окно {window.Id} стоит не на наружной стене."));
                    continue;
                }

                if (brief.Mode == PlanMode.Apartment && !brief.WindowSides.Contains(side))
                    violations.Add(new PlanViolation(Code, $"Окно {window.Id} выходит на запрещённую сторону."));

                var (first, second) = WallNeighbors.Find(areas, wall);
                roomsWithWindow.Add((first ?? second)!.Id);
            }

            violations.AddRange(floor.Rooms
                .Where(r => typesWithWindow.Contains(r.Type) && !roomsWithWindow.Contains(r.Id))
                .Select(r => new PlanViolation(Code, $"{r.Name}: нет окна на наружной стене.")));
        }

        return violations;
    }
}
