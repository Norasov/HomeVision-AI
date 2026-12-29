using HomeVision.Domain.Planning;

namespace HomeVision.Domain.Rules;

/// <summary>П-03. Площадь и ширина комнаты не меньше минимума её типа, а туалет и котельная не вытянуты в коридор.</summary>
public sealed class RoomSizeRule : IPlanRule
{
    private const int MaxSideRatio = 2;
    private static readonly string[] CompactTypes = [RoomCodes.Toilet, RoomCodes.Boiler];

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
            var (shortMm, longMm) = (Math.Min(right - left, bottom - top), Math.Max(right - left, bottom - top));
            if (shortMm < minimum.MinWidthMm)
                violations.Add(new PlanViolation(Code, $"{room.Room.Name}: ширина меньше {minimum.MinWidthMm} мм."));
            if (CompactTypes.Contains(room.Room.Type) && longMm > MaxSideRatio * shortMm)
                violations.Add(new PlanViolation(Code, $"{room.Room.Name}: длина больше ширины более чем в {MaxSideRatio} раза."));
        }

        return violations;
    }
}
