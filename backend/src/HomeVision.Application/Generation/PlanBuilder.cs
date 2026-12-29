using HomeVision.Domain.Geometry;
using HomeVision.Domain.Planning;

namespace HomeVision.Application.Generation;

/// <summary>Переводит схему в план: стены, помещения, двери и окна (шаги 5 и 6 раздела 7.3).</summary>
internal static class PlanBuilder
{
    /// <summary>
    /// Возвращает null, если стены построить нельзя. Если для двери или окна нет места, проём пропускается,
    /// и план отклонят проверки П-04 — П-06.
    /// </summary>
    public static Plan? Build(LayoutNode layout, Brief brief, bool isMirrored, GenerationSettings settings)
    {
        // Размеры дома заданы по наружным граням, а чертёж начинается от внутреннего угла
        var frame = new Frame(brief, isMirrored, outerWallsMm: brief.House is null ? 0 : 2 * settings.ExternalWallMm);
        var drafts = Enumerable.Range(1, brief.House?.Floors ?? 1).Select(number => new Draft(number, [], [])).ToList();

        // Наружные стены могут быть толще перегородок. Чтобы все комнаты считались одинаково,
        // схема делится так, будто и снаружи стоят перегородки, а линии продлеваются до осей наружных стен
        var half = settings.PartitionMm / 2;
        if (!TryPlace(layout, new Rect(-half, -half, frame.WidthMm + half, frame.LengthMm + half), settings.PartitionMm, drafts))
            return null;

        var floors = new List<Floor>();
        foreach (var draft in drafts)
        {
            if (BuildFloor(draft, frame, brief, settings) is not { } floor)
                return null;
            floors.Add(floor);
        }

        return new Plan(brief.Mode, floors);
    }

    private static Floor? BuildFloor(Draft draft, Frame frame, Brief brief, GenerationSettings settings)
    {
        var elevationMm = (draft.Number - 1) * (settings.CeilingHeightMm + settings.FloorSlabMm);
        var floor = new Floor(draft.Number, elevationMm, settings.CeilingHeightMm);
        if (!TryAddWalls(floor, frame, draft.Lines, settings))
            return null;
        foreach (var room in draft.Rooms)
            _ = floor.AddRoom(room with { Anchor = frame.ToPlan(room.Anchor) }).Value;

        var areas = AreaCalculator.CalculateArea(floor);
        if (!areas.IsValid)
            return null;

        var borders = floor.Walls.Select(w => Border.Create(w, areas.Value)).ToList();
        AddDoors(floor, borders, brief, settings);
        AddWindows(floor, areas.Value, borders, brief, settings);
        return floor;
    }

    /// <summary>
    /// Делит прямоугольник по схеме: каждая часть получает свой минимум и долю лишнего места по весу.
    /// Границы идут по осям стен, каждое деление — одна перегородка. Возвращает false, если минимумы не помещаются.
    /// Линия деления попадает на все этажи из drafts, а содержимое StackNode — каждое на свой.
    /// </summary>
    private static bool TryPlace(LayoutNode node, Rect area, int wallMm, IReadOnlyList<Draft> drafts)
    {
        if (node is StackNode stack)
            return stack.Floors.Zip(drafts).All(x => TryPlace(x.First, area, wallMm, [x.Second]));

        if (node is RoomNode { Room: var room })
        {
            foreach (var draft in drafts)
                draft.Rooms.Add(room with { Anchor = new Point((area.Left + area.Right) / 2, (area.Top + area.Bottom) / 2) });
            return true;
        }

        var (isColumns, parts) = (SplitNode)node;
        var (start, end, across) = isColumns
            ? (area.Left, area.Right, area.Bottom - area.Top)
            : (area.Top, area.Bottom, area.Right - area.Left);
        var minSizes = parts.Select(p => p.GetMinSize(isColumns, across, end - start, wallMm)).ToList();
        var spare = end - start - minSizes.Sum(s => (long)s);
        if (spare < 0)
            return false;

        var places = new List<Rect>();
        var (from, usedMinimum, usedWeight) = (start, 0L, 0L);
        for (var i = 0; i < parts.Count; i++)
        {
            usedMinimum += minSizes[i];
            usedWeight += parts[i].Weight;
            var to = end;
            if (i < parts.Count - 1)
            {
                var axis = (int)(start + usedMinimum + spare * usedWeight / node.Weight);
                to = (axis - wallMm / 2 + 5) / 10 * 10 + wallMm / 2;    // до 10 мм округляется грань, а не ось
                var line = isColumns
                    ? new Line(new Point(to, area.Top), new Point(to, area.Bottom))
                    : new Line(new Point(area.Left, to), new Point(area.Right, to));
                foreach (var draft in drafts)
                    draft.Lines.Add(line);
            }

            places.Add(isColumns ? area with { Left = from, Right = to } : area with { Top = from, Bottom = to });
            from = to;
        }

        return parts.Zip(places).All(x => TryPlace(x.First, x.Second, wallMm, drafts));
    }

    private static bool TryAddWalls(Floor floor, Frame frame, List<Line> partitions, GenerationSettings settings)
    {
        var half = settings.ExternalWallMm / 2;
        var corners = new[]
        {
            new Point(-half, -half), new Point(frame.WidthMm + half, -half),
            new Point(frame.WidthMm + half, frame.LengthMm + half), new Point(-half, frame.LengthMm + half)
        };
        var external = corners.Select((c, i) => new Line(c, corners[(i + 1) % 4]));

        return external.All(l => TryAdd(l, settings.ExternalWallMm, isExternal: true))
            && partitions.All(l => TryAdd(new Line(ToOuterAxis(l.From), ToOuterAxis(l.To)), settings.PartitionMm, isExternal: false));

        // Конец перегородки за внутренним контуром переносится на ось наружной стены
        Point ToOuterAxis(Point point) => new(ToAxis(point.X, frame.WidthMm), ToAxis(point.Y, frame.LengthMm));

        int ToAxis(int value, int innerSize) => value < 0 ? -half : value > innerSize ? innerSize + half : value;

        bool TryAdd(Line line, int thicknessMm, bool isExternal)
        {
            var number = floor.Nodes.Count;
            var from = FindOrCreateNode(frame.ToPlan(line.From), ref number);
            var to = FindOrCreateNode(frame.ToPlan(line.To), ref number);
            var wall = Wall.Create($"W{floor.Walls.Count + 1}", from, to, thicknessMm, settings.CeilingHeightMm, isExternal);
            return wall.IsValid && floor.AddWall(wall.Value).IsValid;
        }

        // Узлы появляются только здесь, поэтому номера идут подряд и не повторяются
        Node FindOrCreateNode(Point point, ref int number) =>
            floor.Nodes.FirstOrDefault(n => n.Position == point) ?? new Node($"N{++number}", point.X, point.Y);
    }

    private static void AddDoors(Floor floor, List<Border> borders, Brief brief, GenerationSettings settings)
    {
        var number = 0;
        var hallway = floor.Rooms.First(r => r.Type == (floor.Number == 1 ? RoomCodes.Hallway : RoomCodes.Hall));
        if (floor.Number == 1)
            AddDoor(borders.Where(b => b.Touches(hallway) && b.OuterSide == brief.EntranceSide), settings.EntranceDoorWidthMm);

        // Дверь ведёт в прихожую или холл, а если комната с ней не граничит — в общую комнату
        var passable = floor.Rooms
            .Where(r => RoomCodes.Common.Contains(r.Type))
            .Prepend(hallway)
            .ToList();
        foreach (var room in floor.Rooms.Where(r => r != hallway))
        {
            _ = passable.Exists(next => next != room
                && AddDoor(borders.Where(b => b.Touches(room) && b.Touches(next)), settings.InteriorDoorWidthMm));
        }

        bool AddDoor(IEnumerable<Border> places, int widthMm)
        {
            var wall = places.Select(b => b.Wall).MaxBy(w => w.LengthMm);

            // Две общие комнаты могли уже соединиться этой дверью
            if (wall is not null && floor.Openings.Any(o => o.WallId == wall.Id))
                return true;

            // Запас на толщину примыкающих стен с обеих сторон
            if (wall is null || wall.LengthMm < widthMm + settings.ExternalWallMm)
                return false;

            _ = floor.AddOpening(new Opening(
                $"D{++number}", wall.Id, OpeningType.Door, (wall.LengthMm - widthMm) / 2, widthMm, settings.DoorHeightMm, SillMm: 0)).Value;
            return true;
        }
    }

    /// <summary>
    /// Ставит окно на самую длинную наружную стену. Большой комнате одного мало, поэтому второе стоит
    /// на другой наружной стене, а если её нет — рядом на той же. На единственной стене кухни место второго окна
    /// остаётся двери на террасу, её ставит SitePlanner.
    /// </summary>
    private static void AddWindows(Floor floor, FloorAreas areas, List<Border> borders, Brief brief, GenerationSettings settings)
    {
        var typesWithWindow = brief.Rooms.Where(r => r.NeedsWindow).Select(r => r.Type).ToHashSet();
        var maxAreaMm2 = (long)PlanScore.FloorToWindow * settings.WindowWidthMm * settings.WindowHeightMm;
        var hasTerrace = brief.House?.Objects.Any(o => o.Type == SiteObjectType.Terrace) == true;
        var number = 0;
        foreach (var (room, contour) in areas.Rooms.Where(r => typesWithWindow.Contains(r.Room.Type)))
        {
            var walls = borders
                .Where(b => b.Touches(room) && b.OuterSide is { } side && brief.WindowSides.Contains(side))
                .Select(b => b.Wall)
                .OrderByDescending(w => w.LengthMm)
                .ToList();
            if (walls.Count == 0)
                continue;

            var isBig = contour.AreaMm2 > maxAreaMm2;
            var hasPlaceForTwo = walls[0].LengthMm >= 2 * settings.WindowWidthMm
                && !(hasTerrace && RoomCodes.Kitchens.Contains(room.Type));
            AddToWall(walls[0], count: isBig && walls.Count == 1 && hasPlaceForTwo ? 2 : 1);
            if (isBig && walls.Count > 1)
                AddToWall(walls[1], count: 1);
        }

        // Окна делят стену на равные простенки
        void AddToWall(Wall wall, int count)
        {
            var widthMm = Math.Min(settings.WindowWidthMm, (wall.LengthMm - (count + 1) * settings.ExternalWallMm) / count);
            if (widthMm <= 0)
                return;

            var gapMm = (wall.LengthMm - count * widthMm) / (count + 1);
            for (var i = 0; i < count; i++)
            {
                _ = floor.AddOpening(new Opening(
                    $"O{++number}", wall.Id, OpeningType.Window, gapMm + i * (gapMm + widthMm), widthMm,
                    settings.WindowHeightMm, settings.WindowSillMm)).Value;
            }
        }
    }

    /// <summary>Перегородки и помещения этажа до построения стен.</summary>
    private sealed record Draft(int Number, List<Line> Lines, List<Room> Rooms);

    private sealed record Line(Point From, Point To);

    private sealed record Rect(int Left, int Top, int Right, int Bottom);

    /// <summary>Стена и то, что находится по её сторонам.</summary>
    private sealed record Border(Wall Wall, Room? First, Room? Second, Side? OuterSide)
    {
        public static Border Create(Wall wall, FloorAreas areas)
        {
            var (first, second) = WallNeighbors.Find(areas, wall);
            return new Border(wall, first, second, WallNeighbors.FindOuterSide(areas, wall));
        }

        public bool Touches(Room room) => First == room || Second == room;
    }

    /// <summary>Поворачивает и отражает шаблон, нарисованный со входом снизу, под настоящую сторону входа.</summary>
    private sealed class Frame(Brief brief, bool isMirrored, int outerWallsMm)
    {
        private readonly bool _isRotated = brief.EntranceSide is Side.East or Side.West;

        public int WidthMm => (_isRotated ? brief.LengthMm : brief.WidthMm) - outerWallsMm;

        public int LengthMm => (_isRotated ? brief.WidthMm : brief.LengthMm) - outerWallsMm;

        public Point ToPlan(Point point)
        {
            var x = isMirrored ? WidthMm - point.X : point.X;
            return brief.EntranceSide switch
            {
                Side.North => new Point(x, LengthMm - point.Y),
                Side.East => new Point(point.Y, x),
                Side.West => new Point(LengthMm - point.Y, x),
                _ => new Point(x, point.Y)
            };
        }
    }
}
