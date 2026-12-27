using HomeVision.Domain.Planning;

namespace HomeVision.Domain.Geometry;

/// <summary>Взаимное положение двух стен.</summary>
public static class WallGeometry
{
    /// <summary>
    /// Параллельные стены накладываются, если у них есть общий участок по длине,
    /// а расстояние между осями меньше суммы половин толщин (Г-10).
    /// </summary>
    public static bool Overlap(Wall a, Wall b)
    {
        if (a.IsHorizontal != b.IsHorizontal)
            return false;

        var (axisA, startA, endA) = GetLine(a);
        var (axisB, startB, endB) = GetLine(b);

        return Math.Max(startA, startB) < Math.Min(endA, endB)
            && Math.Abs((long)axisA - axisB) < a.HalfThicknessMm + b.HalfThicknessMm;
    }

    /// <summary>Общая точка осей двух перпендикулярных стен: пересечение, примыкание или угол (Г-09).</summary>
    public static Point? FindMeetingPoint(Wall a, Wall b)
    {
        if (a.IsHorizontal == b.IsHorizontal)
            return null;

        var (axisA, startA, endA) = GetLine(a);
        var (axisB, startB, endB) = GetLine(b);

        if (axisB < startA || axisB > endA || axisA < startB || axisA > endB)
            return null;

        return a.IsHorizontal ? new Point(axisB, axisA) : new Point(axisA, axisB);
    }

    /// <summary>Постоянная координата оси и границы стены вдоль неё.</summary>
    private static (int Axis, int Start, int End) GetLine(Wall wall) => wall.IsHorizontal
        ? (wall.From.Y, Math.Min(wall.From.X, wall.To.X), Math.Max(wall.From.X, wall.To.X))
        : (wall.From.X, Math.Min(wall.From.Y, wall.To.Y), Math.Max(wall.From.Y, wall.To.Y));
}
