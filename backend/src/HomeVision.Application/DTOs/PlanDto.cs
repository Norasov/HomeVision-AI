using HomeVision.Domain.Planning;

namespace HomeVision.Application.DTOs;

/// <summary>План для браузера, формат описан в разделе 5.8 ТЗ. Длины в мм, площади в мм².</summary>
public class PlanDto
{
    public const int CurrentSchemaVersion = 1;

    /// <summary>Версия формата: увеличивается при несовместимом изменении.</summary>
    public int SchemaVersion { get; init; } = CurrentSchemaVersion;
    public PlanMode Mode { get; init; }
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
