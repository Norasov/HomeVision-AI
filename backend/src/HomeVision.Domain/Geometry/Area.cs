namespace HomeVision.Domain.Geometry;

/// <summary>Прямоугольник на участке: левый верхний угол и размеры.</summary>
public readonly record struct Area(int X, int Y, int WidthMm, int LengthMm)
{
    public int Right => X + WidthMm;

    public int Bottom => Y + LengthMm;

    public long AreaMm2 => (long)WidthMm * LengthMm;

    /// <summary>Общая граница пересечением не считается.</summary>
    public bool Overlaps(Area other) =>
        X < other.Right && other.X < Right && Y < other.Bottom && other.Y < Bottom;

    public bool Contains(Area other) =>
        other.X >= X && other.Y >= Y && other.Right <= Right && other.Bottom <= Bottom;

    public Area Move(int x, int y) => this with { X = X + x, Y = Y + y };

    public Area Expand(int marginMm) => new(X - marginMm, Y - marginMm, WidthMm + 2 * marginMm, LengthMm + 2 * marginMm);
}
