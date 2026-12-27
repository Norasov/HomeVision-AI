namespace HomeVision.Domain.Planning;

/// <summary>
/// Помещение. Type — код типа комнаты, например «bedroom». DesiredAreaMm2 — пожелание человека.
/// Фактической площади здесь нет: её вычисляют по стенам вокруг опорной точки (Г-14, Г-15).
/// </summary>
public sealed record Room(string Id, string Type, string Name, long DesiredAreaMm2, Point Anchor);
