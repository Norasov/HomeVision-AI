using HomeVision.Domain.Planning;

namespace HomeVision.Domain.Geometry;

/// <summary>
/// Замкнутая ломаная из горизонтальных и вертикальных сторон. Точки идут по часовой стрелке на чертеже,
/// последняя соединяется с первой.
/// </summary>
public sealed record Contour(IReadOnlyList<Point> Points)
{
    /// <summary>
    /// Сумма X · ΔY по всем сторонам: у горизонтальных ΔY = 0, вертикальные прибавляют или вычитают полосу.
    /// Деления нет, результат точный. При обходе против часовой стрелки площадь отрицательная.
    /// </summary>
    public long AreaMm2 => Sides.Sum(s => (long)s.Start.X * ((long)s.End.Y - s.Start.Y));

    /// <summary>Прямоугольник, в который вписан контур.</summary>
    public (int Left, int Top, int Right, int Bottom) Bounds =>
        (Points.Min(p => p.X), Points.Min(p => p.Y), Points.Max(p => p.X), Points.Max(p => p.Y));

    private IEnumerable<(Point Start, Point End)> Sides =>
        Points.Select((point, i) => (point, Points[(i + 1) % Points.Count]));

    /// <summary>Лежит ли точка строго внутри. Точка на границе внутренней не считается.</summary>
    public bool Contains(Point point)
    {
        if (Sides.Any(s => IsOnSide(point, s.Start, s.End)))
            return false;

        // Луч вправо: у точки внутри контура нечётное число пересечений с вертикальными сторонами
        var crossings = Sides.Count(s =>
            s.Start.X > point.X && s.Start.Y > point.Y != s.End.Y > point.Y);
        return crossings % 2 == 1;
    }

    private static bool IsOnSide(Point point, Point start, Point end) =>
        point.X >= Math.Min(start.X, end.X) && point.X <= Math.Max(start.X, end.X) &&
        point.Y >= Math.Min(start.Y, end.Y) && point.Y <= Math.Max(start.Y, end.Y);
}
