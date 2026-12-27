namespace HomeVision.Domain.Planning;

/// <summary>Прямой отрезок стены между двумя узлами. Создаётся только через проверку в Create.</summary>
public sealed record Wall
{
    public const int DefaultExternalThicknessMm = 300;
    public const int DefaultPartitionThicknessMm = 150;

    private Wall(string id, Node from, Node to, int thicknessMm, int heightMm, bool isExternal)
    {
        Id = id;
        From = from;
        To = to;
        ThicknessMm = thicknessMm;
        HeightMm = heightMm;
        IsExternal = isExternal;
    }

    public string Id { get; private init; }
    public Node From { get; private init; }
    public Node To { get; private init; }
    public int ThicknessMm { get; }
    public int HeightMm { get; }
    public bool IsExternal { get; }

    public bool IsHorizontal => From.Y == To.Y;

    // Стена идёт вдоль одной оси, поэтому второе слагаемое всегда равно нулю
    public int LengthMm => Math.Abs(To.X - From.X) + Math.Abs(To.Y - From.Y);

    /// <summary>Половина толщины. Толщина чётная (Г-07), поэтому деление всегда точное.</summary>
    public int HalfThicknessMm => ThicknessMm / 2;

    public static Result<Wall> Create(
        string id, Node from, Node to, int thicknessMm, int heightMm, bool isExternal = false)
    {
        if (thicknessMm <= 0 || thicknessMm % 2 != 0)
            return Result<Wall>.Fail("Г-07", $"Стена {id}: толщина {thicknessMm} мм должна быть положительной и чётной.");

        if (heightMm <= 0)
            return Result<Wall>.Fail("Г-07", $"Стена {id}: высота {heightMm} мм должна быть положительной.");

        if (from.Position == to.Position)
            return Result<Wall>.Fail("Г-10", $"Стена {id} имеет нулевую длину.");

        if (from.X != to.X && from.Y != to.Y)
            return Result<Wall>.Fail("Г-06", $"Стена {id} должна быть горизонтальной или вертикальной.");

        return Result<Wall>.Ok(new Wall(id, from, to, thicknessMm, heightMm, isExternal));
    }

    /// <summary>Часть этой же стены: те же толщина и высота, другие Id и концы. Узлы должны лежать на её оси.</summary>
    internal Wall Segment(string id, Node from, Node to) => this with { Id = id, From = from, To = to };
}
