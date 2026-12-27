using HomeVision.Domain.Planning;

namespace HomeVision.Domain.Geometry;

/// <summary>
/// Поворачивает участок так, чтобы улица оказалась снизу. Поэтому въезд и дорожку к дому достаточно описать один раз,
/// а не для каждой стороны света. Размеры в конструкторе настоящие, до поворота.
/// </summary>
public sealed class StreetFrame(Side street, int widthMm, int lengthMm)
{
    private bool IsTurned => street is Side.East or Side.West;

    /// <summary>Длина стороны вдоль улицы.</summary>
    public int WidthMm => IsTurned ? lengthMm : widthMm;

    /// <summary>Глубина от улицы.</summary>
    public int LengthMm => IsTurned ? widthMm : lengthMm;

    public Area ToFrame(Area area) => street switch
    {
        Side.North => area with { Y = lengthMm - area.Bottom },
        Side.East => new Area(area.Y, area.X, area.LengthMm, area.WidthMm),
        Side.West => new Area(area.Y, widthMm - area.Right, area.LengthMm, area.WidthMm),
        _ => area
    };

    public Area FromFrame(Area area) => street switch
    {
        Side.North => area with { Y = lengthMm - area.Bottom },
        Side.East => new Area(area.Y, area.X, area.LengthMm, area.WidthMm),
        Side.West => new Area(widthMm - area.Bottom, area.X, area.LengthMm, area.WidthMm),
        _ => area
    };

    /// <summary>Прямая дорожка от двери до улицы. Дом и дверь заданы уже после поворота.</summary>
    public Area GetWalkway(Area house, Area door) =>
        new(door.X, house.Bottom, door.WidthMm, LengthMm - house.Bottom);
}
