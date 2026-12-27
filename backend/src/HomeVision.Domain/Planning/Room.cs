namespace HomeVision.Domain.Planning;

/// <summary>Помещение. Площади здесь нет: её вычисляют по стенам вокруг опорной точки (Г-14, Г-15).</summary>
public sealed record Room(string Id, string Name, Point Anchor);
