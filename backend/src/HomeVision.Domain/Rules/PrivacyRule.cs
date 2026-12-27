using HomeVision.Domain.Planning;

namespace HomeVision.Domain.Rules;

/// <summary>П-05. Путь в общие комнаты и другие спальни не проходит через спальню или санузел.</summary>
public sealed class PrivacyRule : IPlanRule
{
    // Сюда можно войти и через спальню: личный санузел, гардеробная, кладовая
    private static readonly string[] MayBeBehindBedroom = [RoomCodes.Bathroom, RoomCodes.Wardrobe, RoomCodes.Storage];

    private static readonly string[] NotPassable = [RoomCodes.Bedroom, RoomCodes.Children, RoomCodes.Bathroom];

    public string Code => "П-05";

    public IReadOnlyList<PlanViolation> Check(Plan plan, Brief brief) =>
        [.. PlanAreas.Calculate(plan).SelectMany(x =>
        {
            var reachable = RoomAccess.FindReachable(x.Floor, x.Areas, canPass: r => !NotPassable.Contains(r.Type));
            return x.Floor.Rooms
                .Where(r => !reachable.Contains(r.Id) && !MayBeBehindBedroom.Contains(r.Type))
                .Select(r => new PlanViolation(Code, $"{r.Name}: путь проходит через спальню или санузел."));
        })];
}
