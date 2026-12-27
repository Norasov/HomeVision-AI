namespace HomeVision.Domain.Planning;

/// <summary>
/// План квартиры или дома. Все этажи чертятся от левого верхнего угла внутреннего контура первого этажа.
/// HouseOffset — сдвиг этого угла на участке (Г-05), у квартиры его нет.
/// </summary>
public sealed record Plan(IReadOnlyList<Floor> Floors, Point? HouseOffset = null);
