namespace HomeVision.Application.DTOs;

public class RoomTypeDto
{
    public Guid Id { get; init; }
    public string Code { get; init; } = "";
    public string Name { get; init; } = "";
    public long MinAreaMm2 { get; init; }
    public int MinWidthMm { get; init; }
    public long DefaultAreaMm2 { get; init; }
    public bool NeedsWindow { get; init; }
}
