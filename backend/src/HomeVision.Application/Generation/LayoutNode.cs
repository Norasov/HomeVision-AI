using HomeVision.Domain.Planning;

namespace HomeVision.Application.Generation;

/// <summary>
/// Схема расположения комнат: прямоугольник либо целиком занят комнатой, либо делится на части.
/// Weight — какую долю лишнего места получит часть, когда всем хватило минимума.
/// </summary>
public abstract record LayoutNode(long Weight)
{
    /// <summary>
    /// Наименьший размер части вдоль деления, при котором её комнаты не меньше минимума.
    /// acrossMm — её размер поперёк, wallMm — толщина перегородки. Размеры считаются по осям стен.
    /// limitMm — сколько места есть вдоль деления: больший размер не ищется, вместо него возвращается TooLarge.
    /// </summary>
    public abstract int GetMinSize(bool isWidth, int acrossMm, int limitMm, int wallMm);

    /// <summary>Части слева направо.</summary>
    public static LayoutNode? Columns(params IEnumerable<LayoutNode?> parts) => Split(isColumns: true, parts);

    /// <summary>Части сверху вниз.</summary>
    public static LayoutNode? Rows(params IEnumerable<LayoutNode?> parts) => Split(isColumns: false, parts);

    // Пустые группы пропускаются: один шаблон подходит для разного числа комнат
    private static LayoutNode? Split(bool isColumns, IEnumerable<LayoutNode?> parts)
    {
        LayoutNode[] present = [.. parts.OfType<LayoutNode>()];
        return present.Length <= 1 ? present.FirstOrDefault() : new SplitNode(isColumns, present);
    }
}

public sealed record RoomNode(Room Room, long MinAreaMm2, int MinWidthMm, long Weight, int? Floor = null) : LayoutNode(Weight)
{
    public override int GetMinSize(bool isWidth, int acrossMm, int limitMm, int wallMm)
    {
        var innerAcrossMm = acrossMm - wallMm;
        if (innerAcrossMm < MinWidthMm || innerAcrossMm <= 0)
            return TooLarge;

        // Лестнице мало площади: в место должен поместиться целый прямоугольник, одной или другой стороной
        if (Room.Type == RoomCodes.Stairs)
        {
            var longSideMm = (int)(MinAreaMm2 / MinWidthMm);
            return (innerAcrossMm < longSideMm ? longSideMm : MinWidthMm) + wallMm;
        }

        var byArea = (MinAreaMm2 + innerAcrossMm - 1) / innerAcrossMm;    // деление с округлением вверх
        return (int)Math.Min(TooLarge, Math.Max(MinWidthMm, byArea) + wallMm);
    }

    /// <summary>Больше любой стороны квартиры или дома: такая часть точно не поместится.</summary>
    internal const int TooLarge = 1_000_000;
}

public sealed record SplitNode(bool IsColumns, IReadOnlyList<LayoutNode> Parts) : LayoutNode(Parts.Sum(p => p.Weight))
{
    private const int StepMm = 10;

    public override int GetMinSize(bool isWidth, int acrossMm, int limitMm, int wallMm)
    {
        if (isWidth == IsColumns)
            return SumMinSizes(isWidth, acrossMm, limitMm, wallMm);

        // Части лежат поперёк: чем шире полоса, тем короче каждая из них.
        // Двоичный поиск наименьшей ширины, при которой вместе они помещаются в acrossMm
        var (tooSmall, enough) = (0, limitMm / StepMm);
        if (enough <= 0 || !IsEnough(enough))
            return RoomNode.TooLarge;

        while (enough - tooSmall > 1)
        {
            var middle = (tooSmall + enough) / 2;
            if (IsEnough(middle))
                enough = middle;
            else
                tooSmall = middle;
        }

        return enough * StepMm;

        bool IsEnough(int steps) => SumMinSizes(!isWidth, steps * StepMm, acrossMm, wallMm) <= acrossMm;
    }

    private int SumMinSizes(bool isWidth, int acrossMm, int limitMm, int wallMm) =>
        (int)Math.Min(RoomNode.TooLarge, Parts.Sum(p => (long)p.GetMinSize(isWidth, acrossMm, limitMm, wallMm)));
}

/// <summary>
/// Одно и то же место на разных этажах: Floors[0] — что на нём стоит на первом этаже, Floors[1] — на втором.
/// Размер выбирается один на все этажи, поэтому лестница и главные стены оказываются друг над другом.
/// </summary>
public sealed record StackNode(IReadOnlyList<LayoutNode> Floors) : LayoutNode(Floors.Max(f => f.Weight))
{
    public override int GetMinSize(bool isWidth, int acrossMm, int limitMm, int wallMm) =>
        Floors.Max(f => f.GetMinSize(isWidth, acrossMm, limitMm, wallMm));
}
