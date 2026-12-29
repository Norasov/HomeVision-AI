using HomeVision.Domain.Planning;

namespace HomeVision.Domain.Rules;

/// <summary>П-05. Путь в комнаты не проходит через спальню, санузел, туалет или котельную.</summary>
public sealed class PrivacyRule : IPlanRule
{
    // Сюда можно войти и через спальню: личный санузел, гардеробная, кладовая
    private static readonly string[] MayBeBehindBedroom = [RoomCodes.Bathroom, RoomCodes.Wardrobe, RoomCodes.Storage];

    private static readonly string[] NotPassable =
        [RoomCodes.Bedroom, RoomCodes.Children, RoomCodes.Bathroom, RoomCodes.Toilet, RoomCodes.Boiler];

    public string Code => "П-05";

    public IReadOnlyList<PlanViolation> Check(Plan plan, Brief brief) =>
        [.. RoomAccess.FindUnreachable(plan, canPass: r => !NotPassable.Contains(r.Type))
            .Where(r => !MayBeBehindBedroom.Contains(r.Type))
            .Select(r => new PlanViolation(Code, $"{r.Name}: путь проходит через спальню, санузел, туалет или котельную."))];
}
