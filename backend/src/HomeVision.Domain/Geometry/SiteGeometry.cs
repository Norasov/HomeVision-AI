using HomeVision.Domain.Planning;

namespace HomeVision.Domain.Geometry;

/// <summary>Положение дома и площадь сада на участке. Всё вычисляется по стенам и сдвигу дома.</summary>
public static class SiteGeometry
{
    /// <summary>Дом по наружным граням стен в координатах участка.</summary>
    public static Area GetHouse(Plan plan)
    {
        var offset = plan.HouseOffset ?? default;
        return GetOutline(plan.Floors[0]).Move(offset.X, offset.Y);
    }

    /// <summary>Этаж по наружным граням стен, в координатах этажа.</summary>
    public static Area GetOutline(Floor floor)
    {
        var walls = floor.Walls.Where(w => w.IsExternal).ToList();
        var left = walls.Min(w => Math.Min(w.From.X, w.To.X) - w.HalfThicknessMm);
        var top = walls.Min(w => Math.Min(w.From.Y, w.To.Y) - w.HalfThicknessMm);
        var right = walls.Max(w => Math.Max(w.From.X, w.To.X) + w.HalfThicknessMm);
        var bottom = walls.Max(w => Math.Max(w.From.Y, w.To.Y) + w.HalfThicknessMm);
        return new Area(left, top, right - left, bottom - top);
    }

    /// <summary>Место проёма в стене, в координатах этажа.</summary>
    public static Area GetOpening(Floor floor, Opening opening)
    {
        var wall = floor.Walls.First(w => w.Id == opening.WallId);
        var (from, to) = wall.IsHorizontal ? (wall.From.X, wall.To.X) : (wall.From.Y, wall.To.Y);

        // Отступ измеряется от начального узла, а стена может идти и справа налево
        var start = from < to ? from + opening.OffsetMm : from - opening.OffsetMm - opening.WidthMm;
        return wall.IsHorizontal
            ? new Area(start, wall.From.Y - wall.HalfThicknessMm, opening.WidthMm, wall.ThicknessMm)
            : new Area(wall.From.X - wall.HalfThicknessMm, start, wall.ThicknessMm, opening.WidthMm);
    }

    /// <summary>Саду остаётся всё место, не занятое домом и постройками (шаг 2 раздела 7.3).</summary>
    public static long GetGardenMm2(Plan plan) => plan.Site is { } site
        ? (long)site.WidthMm * site.LengthMm - GetHouse(plan).AreaMm2 - site.Objects.Sum(o => o.Zone.AreaMm2)
        : 0;
}
