using HomeVision.Domain.Geometry;

namespace HomeVision.Domain.Planning;

public enum SiteObjectType
{
    Driveway,
    Garage,
    Canopy,
    Terrace,
    Pool
}

/// <summary>Объект участка. MarginMm — свободная полоса вокруг него, например проход вокруг бассейна.</summary>
public sealed record SiteObject(SiteObjectType Type, Area Area, int MarginMm = 0)
{
    /// <summary>Место вместе с проходом: здесь не может стоять ничего другого.</summary>
    public Area Zone => Area.Expand(MarginMm);
}

/// <summary>
/// Участок. Начало координат — левый верхний угол границы (Г-02). Положение дома хранится в Plan.HouseOffset.
/// Unmet — желательные объекты, которым не хватило места.
/// </summary>
public sealed record SitePlan(
    int WidthMm, int LengthMm, Side EntranceSide,
    IReadOnlyList<SiteObject> Objects, IReadOnlyList<SiteObjectType> Unmet);
