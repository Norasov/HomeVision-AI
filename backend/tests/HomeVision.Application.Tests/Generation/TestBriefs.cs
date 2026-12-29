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
        Create("storage", "Кладовая", 2 * SquareMeter, 1000, 3 * SquareMeter, false),
        Create("kitchenDining", "Кухня-столовая", 20 * SquareMeter, 3000, 30 * SquareMeter, true),
        Create("wardrobe", "Гардеробная", 2 * SquareMeter, 1000, 6 * SquareMeter, false),
        Create("hall", "Холл", 0, 1000, 14 * SquareMeter, false),
        Create("toilet", "Туалет", 1_800_000, 1200, 2_500_000, false),
        Create("boiler", "Котельная", 6 * SquareMeter, 2000, 7 * SquareMeter, true)
    ];

    public static Brief FromArea(decimal areaM2, Side entrance = Side.South, params RoomRequestDto[] rooms) => Create(
        new ApartmentDto { TotalAreaM2 = areaM2, EntranceSide = entrance }, rooms);

    public static Brief Create(ApartmentDto apartment, params RoomRequestDto[] rooms) => Create(
        new BriefDto { Mode = PlanMode.Apartment, Apartment = apartment, Rooms = rooms.Length == 0 ? null : [.. rooms] });

    /// <summary>Квартира, для которой комнаты выбирает сервер.</summary>
    public static Brief CreateDefault(decimal areaM2, int? residents) => Create(
        new BriefDto { Mode = PlanMode.Apartment, Apartment = new ApartmentDto { TotalAreaM2 = areaM2 }, Residents = residents });

    private static Brief Create(BriefDto dto)
    {
        var (brief, errors) = BriefFactory.CreateApartment(dto, RoomTypes);
        Assert.Empty(errors);
        Assert.NotNull(brief);
        return brief;
    }

    /// <summary>Анкета дома, в которой ошибок быть не должно.</summary>
    public static Brief CreateHouse(BriefDto dto)
    {
        var (brief, errors) = HouseBriefFactory.Create(dto, RoomTypes, new GenerationSettings());
        Assert.Empty(errors);
        Assert.NotNull(brief);
        return brief;
    }

    /// <summary>Дом из приложения Б ТЗ.</summary>
    public static BriefDto ControlHouse(Side street = Side.South) => new()
    {
        Mode = PlanMode.House,
        Site = street is Side.South or Side.North
            ? new SiteDto { WidthMm = 20_000, LengthMm = 30_000, EntranceSide = street }
            : new SiteDto { WidthMm = 30_000, LengthMm = 20_000, EntranceSide = street },
        House = new HouseDto { Floors = 2, TotalAreaM2 = 200 },
        Residents = 7,
        Rooms =
        [
            HouseRoom("living", 18, 1), HouseRoom("kitchenDining", 30, 1), HouseRoom("bedroom", 14, 1),
            HouseRoom("bathroom", 5, 1), HouseRoom("hallway", 8, 1), HouseRoom("storage", 3, 1),
            HouseRoom("bedroom", 17, 2, count: 3), HouseRoom("bathroom", 6, 2), HouseRoom("wardrobe", 6, 2)
        ],
        Outdoor = new OutdoorDto
        {
            GarageSpaces = new SpacesDto { Value = 1 },
            CanopySpaces = new SpacesDto { Value = 1 },
            Terrace = new SizedObjectDto { Required = false },
            Pool = new SizedObjectDto { WidthMm = 4_000, LengthMm = 8_000, Required = false },
            Garden = new GardenDto { Required = false }
        }
    };

    public static RoomRequestDto HouseRoom(string type, decimal? areaM2 = null, int? floor = null, int count = 1) =>
        new() { Type = type, Count = count, DesiredAreaM2 = areaM2, Floor = floor };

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
