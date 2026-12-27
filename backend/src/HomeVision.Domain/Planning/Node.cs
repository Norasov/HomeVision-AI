namespace HomeVision.Domain.Planning;

/// <summary>Узел: точка на оси стены, где она начинается, заканчивается или встречает другую (Г-06).</summary>
public sealed record Node(string Id, int X, int Y)
{
    public Point Position => new(X, Y);
}
