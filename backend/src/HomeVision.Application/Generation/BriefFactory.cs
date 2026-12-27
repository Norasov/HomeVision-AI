using HomeVision.Application.DTOs;
using HomeVision.Domain.Entities;
using HomeVision.Domain.Planning;

namespace HomeVision.Application.Generation;

/// <summary>Проверяет связанные поля анкеты (API-07) и подставляет значения по умолчанию из раздела 7.6 ТЗ.</summary>
public static class BriefFactory
{
    private const long SquareMeter = 1_000_000;
    private const int MinAreaM2 = 20;
    private const int MaxAreaM2 = 300;
    private const int MaxRoomsPerFloor = 15;

    /// <summary>Возвращает готовую анкету или список ошибок, если её нельзя принять.</summary>
    public static (Brief? Brief, IReadOnlyList<string> Errors) CreateApartment(BriefDto dto, IReadOnlyList<RoomType> roomTypes)
    {
        if (dto.Apartment is not { } apartment)
            return Fail("Поле apartment обязательно для квартиры.");

        var hasArea = apartment is { TotalAreaM2: not null, WidthMm: null, LengthMm: null };
        var hasSides = apartment is { TotalAreaM2: null, WidthMm: not null, LengthMm: not null };
        if (!hasArea && !hasSides)
            return Fail("В apartment укажите либо totalAreaM2, либо widthMm и lengthMm.");

        var areaM2 = apartment.TotalAreaM2 ?? (long)apartment.WidthMm!.Value * apartment.LengthMm!.Value / (decimal)SquareMeter;
        if (areaM2 is < MinAreaM2 or > MaxAreaM2)
            return Fail($"Площадь квартиры — от {MinAreaM2} до {MaxAreaM2} м².");

        if (dto.Rooms is { } given && (given.Count == 0 || given.Contains(null!)))
            return Fail("Список rooms пуст. Не передавайте поле, чтобы взять комнаты по умолчанию.");

        var rooms = dto.Rooms ?? GetDefaultRooms(areaM2);
        var unknown = rooms.Where(r => roomTypes.All(t => t.Code != r.Type)).Select(r => r.Type).Distinct().ToList();
        if (unknown.Count > 0)
            return Fail($"Неизвестный тип комнаты: {string.Join(", ", unknown)}.");
        if (rooms.Sum(r => (long)r.Count) > MaxRoomsPerFloor)
            return Fail($"На этаже может быть не больше {MaxRoomsPerFloor} помещений.");

        // Только площадь: прямоугольник 2:3, длинная сторона — ширина
        var areaMm2 = (long)(areaM2 * SquareMeter);
        var entranceSide = apartment.EntranceSide ?? Side.South;
        var brief = new Brief(
            PlanMode.Apartment,
            apartment.WidthMm ?? RoundedRoot(areaMm2 * 3 / 2),
            apartment.LengthMm ?? RoundedRoot(areaMm2 * 2 / 3),
            IsAssumed: hasArea,
            entranceSide,
            [.. apartment.WindowSides?.Distinct() ?? Enum.GetValues<Side>().Where(s => s != entranceSide)],
            [.. rooms.Select(r => CreateRequest(r, roomTypes.First(t => t.Code == r.Type)))]);
        return (brief, []);

        static (Brief?, IReadOnlyList<string>) Fail(string error) => (null, [error]);
    }

    private static RoomRequest CreateRequest(RoomRequestDto room, RoomType type) => new(
        type.Code,
        type.Name,
        room.Count,
        room.DesiredAreaM2 is { } areaM2 ? (long)(areaM2 * SquareMeter) : type.DefaultAreaMm2,
        IsAreaAssumed: room.DesiredAreaM2 is null,
        type.MinAreaMm2,
        type.MinWidthMm,
        type.NeedsWindow,
        room.Required);

    private static List<RoomRequestDto> GetDefaultRooms(decimal areaM2) =>
    [
        new() { Type = RoomCodes.KitchenLiving },
        new() { Type = RoomCodes.Bedroom, Count = areaM2 switch { < 45 => 1, <= 75 => 2, _ => 3 } },
        new() { Type = RoomCodes.Bathroom },
        new() { Type = RoomCodes.Hallway }
    ];

    /// <summary>Квадратный корень, округлённый до 10 мм. Подбор вместо Math.Sqrt, чтобы обойтись без double.</summary>
    private static int RoundedRoot(long value)
    {
        var root = 0L;
        while ((root + 5) * (root + 5) <= value)
            root += 10;
        return (int)root;
    }
}
