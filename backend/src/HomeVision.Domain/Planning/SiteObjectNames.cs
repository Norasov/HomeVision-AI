namespace HomeVision.Domain.Planning;

/// <summary>Русские названия объектов участка для сообщений.</summary>
public static class SiteObjectNames
{
    public static string Get(SiteObjectType type) => type switch
    {
        SiteObjectType.Driveway => "въезд",
        SiteObjectType.Garage => "гараж",
        SiteObjectType.Canopy => "навес",
        SiteObjectType.Terrace => "терраса",
        _ => "бассейн"
    };
}
