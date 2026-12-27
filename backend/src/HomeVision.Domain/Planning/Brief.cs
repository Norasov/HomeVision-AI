namespace HomeVision.Domain.Planning;

/// <summary>
/// Подтверждённая анкета: все значения по умолчанию уже подставлены. Размеры в мм:
/// у квартиры внутренние, у дома по наружным граням.
/// IsAssumed — стороны не указал человек, их вычислил сервер по площади.
/// </summary>
public sealed record Brief(
    PlanMode Mode,
    int WidthMm,
    int LengthMm,
    bool IsAssumed,
    Side EntranceSide,
    IReadOnlyList<Side> WindowSides,
    IReadOnlyList<RoomRequest> Rooms,
    HouseBrief? House = null)
{
    /// <summary>Площадь квартиры или одного этажа дома.</summary>
    public long AreaMm2 => (long)WidthMm * LengthMm;
}

/// <summary>
/// Комнаты одного типа. Минимумы копируются из справочника, поэтому запуск можно повторить,
/// даже если справочник потом изменят (ПВ-05). IsAreaAssumed — площадь взята по умолчанию.
/// Floor — этаж дома, null означает любой.
/// </summary>
public sealed record RoomRequest(
    string Type,
    string Name,
    int Count,
    long DesiredAreaMm2,
    bool IsAreaAssumed,
    long MinAreaMm2,
    int MinWidthMm,
    bool NeedsWindow,
    bool Required,
    int? Floor = null);
