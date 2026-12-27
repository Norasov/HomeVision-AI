using HomeVision.Domain.Planning;

namespace HomeVision.Application.DTOs;

/// <summary>План для браузера, формат описан в разделе 5.8 ТЗ. Длины в мм, площади в мм².</summary>
public class PlanDto
{
    public const int CurrentSchemaVersion = 1;

    /// <summary>Версия формата: увеличивается при несовместимом изменении.</summary>
    public int SchemaVersion { get; init; } = CurrentSchemaVersion;
    public PlanMode Mode { get; init; }

    /// <summary>Участок дома, у квартиры null.</summary>
    public SitePlanDto? Site { get; init; }

    public IReadOnlyList<FloorDto> Floors { get; init; } = [];
}

public class FloorDto
{
    public int Number { get; init; }
    public int ElevationMm { get; init; }
    public int HeightMm { get; init; }
    public IReadOnlyList<NodeDto> Nodes { get; init; } = [];
    public IReadOnlyList<WallDto> Walls { get; init; } = [];
    public IReadOnlyList<OpeningDto> Openings { get; init; } = [];
    public IReadOnlyList<RoomDto> Rooms { get; init; } = [];

    /// <summary>Места лестниц. То же помещение есть и в rooms.</summary>
    public IReadOnlyList<StairsDto> Stairs { get; init; } = [];
}

/// <summary>Координаты от левого верхнего угла участка. Чертёж этажа сдвигается на houseOffset.</summary>
public class SitePlanDto
{
    public int WidthMm { get; init; }
    public int LengthMm { get; init; }
    public Side EntranceSide { get; init; }
    public PointDto HouseOffset { get; init; } = new();
    public IReadOnlyList<SiteObjectDto> Objects { get; init; } = [];

    /// <summary>Желательные объекты, которым не хватило места.</summary>
    public IReadOnlyList<SiteObjectType> Unmet { get; init; } = [];

    /// <summary>Сад: всё место, не занятое домом и объектами.</summary>
    public long GardenAreaMm2 { get; init; }
}

public class SiteObjectDto
{
    public SiteObjectType Type { get; init; }
    public int X { get; init; }
    public int Y { get; init; }
    public int WidthMm { get; init; }
    public int LengthMm { get; init; }

    /// <summary>Свободный проход вокруг объекта, в размеры не входит.</summary>
    public int MarginMm { get; init; }
}

public class StairsDto
{
    public int X { get; init; }
    public int Y { get; init; }
    public int WidthMm { get; init; }
    public int LengthMm { get; init; }
}

public class NodeDto
{
    public string Id { get; init; } = "";
    public int X { get; init; }
    public int Y { get; init; }
}

public class WallDto
{
    public string Id { get; init; } = "";
    public string From { get; init; } = "";
    public string To { get; init; } = "";
    public int ThicknessMm { get; init; }
    public int HeightMm { get; init; }
    public bool IsExternal { get; init; }
}

public class OpeningDto
{
    public string Id { get; init; } = "";
    public string WallId { get; init; } = "";
    public OpeningType Type { get; init; }
    public int OffsetMm { get; init; }
    public int WidthMm { get; init; }
    public int HeightMm { get; init; }
    public int SillMm { get; init; }
}

public class RoomDto
{
    public string Id { get; init; } = "";
    public string Type { get; init; } = "";
    public string Name { get; init; } = "";
    public long DesiredAreaMm2 { get; init; }
    public long AreaMm2 { get; init; }
    public PointDto Anchor { get; init; } = new();
    public IReadOnlyList<PointDto> Contour { get; init; } = [];
}

public class PointDto
{
    public int X { get; init; }
    public int Y { get; init; }
}
