namespace HomeVision.Domain.Planning;

public enum PlanMode
{
    Apartment,
    House
}

/// <summary>
/// План квартиры или дома. Все этажи чертятся от левого верхнего угла внутреннего контура первого этажа.
/// HouseOffset — сдвиг этого угла на участке (Г-05), у квартиры его нет, как и участка Site.
/// </summary>
public sealed record Plan(
    PlanMode Mode, IReadOnlyList<Floor> Floors, Point? HouseOffset = null, SitePlan? Site = null);
