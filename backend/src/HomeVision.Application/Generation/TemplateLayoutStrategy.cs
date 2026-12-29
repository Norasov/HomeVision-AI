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
    public const string TemplatesVersion = "2";

    private static readonly string[] PrivateTypes = [RoomCodes.Bedroom, RoomCodes.Children];
    private static readonly string[] ServiceTypes =
        [RoomCodes.Bathroom, RoomCodes.Toilet, RoomCodes.Storage, RoomCodes.Wardrobe];

    private static readonly Func<RoomGroups, LayoutNode?>[] Templates = [SideKitchen, CentralHall, BottomHall, BedroomRow, Corridor, LongHall];

    // Если окна только на одной или двух сторонах, комнаты нужно ставить вдоль этих сторон
    private const int FewWindowSides = 2;
    private static readonly Func<RoomGroups, LayoutNode?>[] FewWindowTemplates =
        [.. Templates, TightSideKitchen, OppositeWindows, SideWindows, EntranceWindows, WindowsOnBothSides];

    public bool CanHandle(Brief brief) =>
        brief.Mode == PlanMode.Apartment
        && brief.Rooms.Where(r => r.Type == RoomCodes.Hallway).Sum(r => r.Count) == 1
        && brief.Rooms.Any(r => RoomCodes.Common.Contains(r.Type))
        && brief.Rooms.All(r => r.Type == RoomCodes.Hallway
            || RoomCodes.Common.Contains(r.Type) || PrivateTypes.Contains(r.Type) || ServiceTypes.Contains(r.Type));

    public Plan? TryBuild(Brief brief, long candidateSeed, GenerationSettings settings)
    {
        var random = new SplitMix64(candidateSeed);
        var nodes = CandidateRooms.Create(brief, random);
        var groups = new RoomGroups(
            nodes.Where(n => RoomCodes.Common.Contains(n.Room.Type)).ToList(),
            nodes.Where(n => PrivateTypes.Contains(n.Room.Type)).ToList(),
            nodes.First(n => n.Room.Type == RoomCodes.Hallway),
            nodes.Where(n => ServiceTypes.Contains(n.Room.Type)).ToList());
        CandidateRooms.Shuffle(groups.Private, random);

        var templates = brief.WindowSides.Count <= FewWindowSides ? FewWindowTemplates : Templates;
        var layout = templates[random.Next(templates.Length)](groups)!;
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

    /// <summary>
    /// То же, что SideKitchen, но почти вся лишняя ширина достаётся последней спальне. Под ней санузел,
    /// и в тесной квартире иначе не остаётся места для её двери в прихожую.
    /// </summary>
    private static LayoutNode? TightSideKitchen(RoomGroups g) => SideKitchen(g with
    {
        Private = [.. g.Private.SkipLast(1).Select(TakeNoSpare), .. g.Private.TakeLast(1)],
        Service = [.. g.Service.Select(TakeNoSpare)]
    });

    private static RoomNode TakeNoSpare(RoomNode room) => room with { Weight = 1 };

    /// <summary>Окна напротив входа: все комнаты с окнами в ряд, прихожая вдоль них.</summary>
    private static LayoutNode? OppositeWindows(RoomGroups g) => Rows(
        Columns([.. g.Common, .. g.Private]),
        Columns(Rows(g.Service), g.Hallway));

    /// <summary>Окна сбоку от входа: комнаты с окнами друг над другом, прихожая вдоль них. Санузел не растёт, чтобы не закрыть дверь кухни.</summary>
    private static LayoutNode? SideWindows(RoomGroups g) => Columns(
        Rows(Columns(g.Service.Select(TakeNoSpare)), g.Hallway),
        Rows([.. g.Common, .. g.Private]));

    /// <summary>Окна на стороне входа: прихожая стоит между комнатами, санузел в глубине за ней.</summary>
    private static LayoutNode? EntranceWindows(RoomGroups g) => Columns(
        [.. g.Private.Skip(1), .. g.Common, Rows(Columns(g.Service), g.Hallway), .. g.Private.Take(1)]);

    /// <summary>Окна слева и справа от входа: прихожая посередине, комнаты по обе стороны.</summary>
    private static LayoutNode? WindowsOnBothSides(RoomGroups g) => Columns(
        Rows([.. g.Common, .. g.Private.Take(1)]),
        Rows(Columns(g.Service), g.Hallway),
        Rows(g.Private.Skip(1)));

    private sealed record RoomGroups(
        List<RoomNode> Common, List<RoomNode> Private, RoomNode Hallway, List<RoomNode> Service);
}
