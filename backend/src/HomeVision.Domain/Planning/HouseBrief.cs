namespace HomeVision.Domain.Planning;

/// <summary>
/// Часть анкеты, которая есть только у дома. Отступ и размеры въезда копируются из настроек:
/// тогда проверкам хватает анкеты. Residents влияет только на набор комнат по умолчанию.
/// </summary>
public sealed record HouseBrief(
    int Floors,
    int? Residents,
    int SiteWidthMm,
    int SiteLengthMm,
    bool IsSiteAssumed,
    int MarginMm,
    int DrivewayMinWidthMm,
    long DrivewayMinAreaMm2,
    IReadOnlyList<SiteObjectRequest> Objects)
{
    public long SiteAreaMm2 => (long)SiteWidthMm * SiteLengthMm;
}

/// <summary>Объект участка, который попросил человек. MarginMm — проход вокруг него.</summary>
public sealed record SiteObjectRequest(SiteObjectType Type, int WidthMm, int LengthMm, int MarginMm, bool Required)
{
    public long AreaMm2 => (WidthMm + 2L * MarginMm) * (LengthMm + 2L * MarginMm);
}
