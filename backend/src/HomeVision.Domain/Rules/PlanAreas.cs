using HomeVision.Domain.Geometry;
using HomeVision.Domain.Planning;

namespace HomeVision.Domain.Rules;

internal static class PlanAreas
{
    /// <summary>
    /// Этажи вместе с площадями. Этаж с ошибкой геометрии пропускается: о нём сообщает только BoundsRule,
    /// иначе одна ошибка повторилась бы в каждой проверке.
    /// </summary>
    public static IEnumerable<(Floor Floor, FloorAreas Areas)> Calculate(Plan plan) => plan.Floors
        .Select(floor => (Floor: floor, Result: AreaCalculator.CalculateArea(floor)))
        .Where(x => x.Result.IsValid)
        .Select(x => (x.Floor, x.Result.Value));
}
