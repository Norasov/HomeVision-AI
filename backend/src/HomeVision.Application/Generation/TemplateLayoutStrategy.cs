using HomeVision.Domain.Planning;
using static HomeVision.Application.Generation.LayoutNode;

namespace HomeVision.Application.Generation;

/// <summary>
/// Растягивает готовые шаблоны квартиры. Шаблоны нарисованы со входом снизу. Случайно выбираются шаблон,
/// отражение, порядок спален и размеры комнат.
/// </summary>
public sealed class TemplateLayoutStrategy : ILayoutStrategy
{
    /// <summary>Увеличить при любом изменении шаблонов: версия сохраняется вместе с запуском (ПВ-05).</summary>
    public const string TemplatesVersion = "1";

    private static readonly string[] PrivateTypes = [RoomCodes.Bedroom, RoomCodes.Children];
    private static readonly string[] ServiceTypes = [RoomCodes.Bathroom, RoomCodes.Storage, RoomCodes.Wardrobe];

    private static readonly Func<RoomGroups, LayoutNode?>[] Templates = [SideKitchen, CentralHall, BottomHall, BedroomRow, Corridor, LongHall];

    public bool CanHandle(Brief brief) =>
        brief.Mode == PlanMode.Apartment
        && brief.Rooms.Where(r => r.Type == RoomCodes.Hallway).Sum(r => r.Count) == 1
        && brief.Rooms.Any(r => RoomCodes.Common.Contains(r.Type))
        && brief.Rooms.All(r => r.Type == RoomCodes.Hallway
            || RoomCodes.Common.Contains(r.Type) || PrivateTypes.Contains(r.Type) || ServiceTypes.Contains(r.Type));

    public Plan? TryBuild(Brief brief, long candidateSeed, GenerationSettings settings)
    {
        var random = new SplitMix64(candidateSeed);
        var nodes = CreateRooms(brief, random);
        var groups = new RoomGroups(
            nodes.Where(n => RoomCodes.Common.Contains(n.Room.Type)).ToList(),
            nodes.Where(n => PrivateTypes.Contains(n.Room.Type)).ToList(),
            nodes.First(n => n.Room.Type == RoomCodes.Hallway),
            nodes.Where(n => ServiceTypes.Contains(n.Room.Type)).ToList());
        Shuffle(groups.Private, random);

        var layout = Templates[random.Next(Templates.Length)](groups)!;
        return PlanBuilder.Build(layout, brief, isMirrored: random.Next(2) == 1, settings);
    }

    /// <summary>Кухня во всю глубину сбоку, спальни в ряд напротив входа. Так устроена контрольная квартира.</summary>
    private static LayoutNode? SideKitchen(RoomGroups g) => Columns(
        Rows(g.Common),
        Rows(Columns(g.Private), Columns(g.Hallway, Rows(g.Service))));

    /// <summary>Прихожая в середине, кухня с одной стороны, спальни друг над другом с другой.</summary>
    private static LayoutNode? CentralHall(RoomGroups g) => Columns(
        Rows(g.Common),
        Rows(Columns(g.Service), g.Hallway),
        Rows(g.Private));

    /// <summary>Кухня и спальни в ряд напротив входа, последняя спальня рядом с прихожей.</summary>
    private static LayoutNode? BottomHall(RoomGroups g) => Rows(
        Columns([.. g.Common, .. g.Private.SkipLast(1)]),
        Columns([.. g.Private.TakeLast(1), g.Hallway, Rows(g.Service)]));

    /// <summary>Все спальни в ряд напротив входа, кухня рядом с прихожей. Дальняя спальня может открываться в кухню-гостиную.</summary>
    private static LayoutNode? BedroomRow(RoomGroups g) => Rows(
        Columns(g.Private),
        Columns([.. g.Common, g.Hallway, Rows(g.Service)]));

    /// <summary>Кухня в глубине квартиры, к ней ведёт коридор с комнатами по обе стороны. Подходит, если вход на короткой стороне.</summary>
    private static LayoutNode? Corridor(RoomGroups g)
    {
        LayoutNode[] others = [.. g.Private, .. g.Service];
        return Rows(
            Columns(g.Common),
            Columns(Rows(others.Where((_, i) => i % 2 == 0)), g.Hallway, Rows(others.Where((_, i) => i % 2 == 1))));
    }

    /// <summary>Прихожая во всю глубину: с одной стороны кухня и санузел, с другой спальни.</summary>
    private static LayoutNode? LongHall(RoomGroups g) => Columns(
        Rows([.. g.Common, .. g.Service]),
        g.Hallway,
        Rows(g.Private));

    private static List<RoomNode> CreateRooms(Brief brief, SplitMix64 random)
    {
        var nodes = new List<RoomNode>();
        var number = 0;
        foreach (var type in brief.Rooms.GroupBy(r => r.Type))
        {
            var isSeveral = type.Sum(r => r.Count) > 1;
            var numberInType = 0;
            foreach (var request in type.SelectMany(r => Enumerable.Repeat(r, r.Count)))
            {
                number++;
                numberInType++;

                // Желательные комнаты есть только у части кандидатов, прихожая нужна любому шаблону
                if (!request.Required && request.Type != RoomCodes.Hallway && random.Next(2) == 0)
                    continue;

                var room = new Room(
                    $"R{number}", request.Type, isSeveral ? $"{request.Name} {numberInType}" : request.Name,
                    request.DesiredAreaMm2, Anchor: default);
                nodes.Add(new RoomNode(
                    room, request.MinAreaMm2, request.MinWidthMm, Weight: request.DesiredAreaMm2 * random.Next(1, 201)));
            }
        }

        return nodes;
    }

    private static void Shuffle(List<RoomNode> rooms, SplitMix64 random)
    {
        for (var i = rooms.Count - 1; i > 0; i--)
        {
            var j = random.Next(i + 1);
            (rooms[i], rooms[j]) = (rooms[j], rooms[i]);
        }
    }

    private sealed record RoomGroups(
        List<RoomNode> Common, List<RoomNode> Private, RoomNode Hallway, List<RoomNode> Service);
}
