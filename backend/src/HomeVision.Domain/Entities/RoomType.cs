namespace HomeVision.Domain.Entities;

/// <summary>Тип комнаты и её допустимые размеры (раздел 7.4 ТЗ).</summary>
public class RoomType
{
    public Guid Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public long MinAreaMm2 { get; set; }
    public int MinWidthMm { get; set; }
    public long DefaultAreaMm2 { get; set; }
    public bool NeedsWindow { get; set; }
}
