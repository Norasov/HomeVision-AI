namespace HomeVision.Domain.Planning;

public enum OpeningType
{
    Door,
    Window
}

/// <summary>Проём в отрезке стены. Отступ измеряется от начального узла стены (Г-11).</summary>
public sealed record Opening(
    string Id, string WallId, OpeningType Type, int OffsetMm, int WidthMm, int HeightMm, int SillMm)
{
    public long EndMm => (long)OffsetMm + WidthMm;

    public long TopMm => (long)SillMm + HeightMm;
}
