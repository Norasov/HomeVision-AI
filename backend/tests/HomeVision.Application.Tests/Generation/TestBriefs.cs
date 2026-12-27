using HomeVision.Application.DTOs;
using HomeVision.Application.Generation;
using HomeVision.Domain.Entities;
using HomeVision.Domain.Planning;

namespace HomeVision.Application.Tests.Generation;

internal static class TestBriefs
{
    private const long SquareMeter = 1_000_000;

    /// <summary>Часть справочника, значения из раздела 7.4 ТЗ.</summary>
    public static readonly IReadOnlyList<RoomType> RoomTypes =
    [
        Create("living", "Гостиная", 16 * SquareMeter, 3000, 18 * SquareMeter, true),
        Create("kitchenLiving", "Кухня-гостиная", 20 * SquareMeter, 3000, 26 * SquareMeter, true),
        Create("kitchen", "Кухня", 8 * SquareMeter, 2200, 10 * SquareMeter, true),
        Create("bedroom", "Спальня", 10 * SquareMeter, 2500, 15 * SquareMeter, true),
        Create("children", "Детская", 9 * SquareMeter, 2200, 10 * SquareMeter, true),
        Create("bathroom", "Санузел", 3_500_000, 1500, 5 * SquareMeter, false),
        Create("hallway", "Прихожая", 3 * SquareMeter, 1200, 7 * SquareMeter, false),
        Create("storage", "Кладовая", 2 * SquareMeter, 1000, 3 * SquareMeter, false)
    ];

    public static Brief FromArea(decimal areaM2, Side entrance = Side.South, params RoomRequestDto[] rooms) => Create(
        new ApartmentDto { TotalAreaM2 = areaM2, EntranceSide = entrance }, rooms);

    public static Brief Create(ApartmentDto apartment, params RoomRequestDto[] rooms)
    {
        var (brief, errors) = BriefFactory.CreateApartment(
            new BriefDto { Mode = PlanMode.Apartment, Apartment = apartment, Rooms = rooms.Length == 0 ? null : [.. rooms] },
            RoomTypes);
        Assert.Empty(errors);
        Assert.NotNull(brief);
        return brief;
    }

    public static RoomRequestDto Room(string type, int count = 1, decimal? areaM2 = null, bool required = true) =>
        new() { Type = type, Count = count, DesiredAreaM2 = areaM2, Required = required };

    private static RoomType Create(
        string code, string name, long minAreaMm2, int minWidthMm, long defaultAreaMm2, bool needsWindow) => new()
        {
            Code = code,
            Name = name,
            MinAreaMm2 = minAreaMm2,
            MinWidthMm = minWidthMm,
            DefaultAreaMm2 = defaultAreaMm2,
            NeedsWindow = needsWindow
        };
}
