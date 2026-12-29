using HomeVision.Application.DTOs;
using HomeVision.Domain.Entities;
using HomeVision.Domain.Planning;

namespace HomeVision.Application.Generation;

/// <summary>Проверяет связанные поля анкеты (API-07) и подставляет значения по умолчанию из раздела 7.6 ТЗ.</summary>
public static class BriefFactory
{
    internal const long SquareMeter = 1_000_000;
    private const int MinAreaM2 = 20;
    private const int MaxAreaM2 = 300;
    internal const int MaxRoomsPerFloor = 15;
    private const int ResidentsForSecondBathroom = 4;

    /// <summary>Возвращает готовую анкету или список ошибок, если её нельзя принять.</summary>
    public static (Brief? Brief, IReadOnlyList<string> Errors) CreateApartment(BriefDto dto, IReadOnlyList<RoomType> roomTypes)
    {
        if (dto.Apartment is not { } apartment)
            return Fail("Укажите либо площадь квартиры, либо её ширину и длину.");

        var hasArea = apartment is { TotalAreaM2: not null, WidthMm: null, LengthMm: null };
        var hasSides = apartment is { TotalAreaM2: null, WidthMm: not null, LengthMm: not null };
        if (!hasArea && !hasSides)
            return Fail("Укажите либо площадь квартиры, либо её ширину и длину.");

        var areaM2 = apartment.TotalAreaM2 ?? (long)apartment.WidthMm!.Value * apartment.LengthMm!.Value / (decimal)SquareMeter;
        if (areaM2 is < MinAreaM2 or > MaxAreaM2)
            return Fail($"Площадь квартиры — от {MinAreaM2} до {MaxAreaM2} м².");

        var rooms = dto.Rooms ?? GetDefaultRooms(areaM2, dto.Residents);
        if (FindRoomError(rooms, roomTypes) is { } error)
            return Fail(error);
        if (rooms.Exists(r => r.Type == RoomCodes.Boiler))
            return Fail("Котельная бывает только в доме.");
        if (rooms.Sum(r => (long)r.Count) > MaxRoomsPerFloor)
            return Fail($"На этаже может быть не больше {MaxRoomsPerFloor} помещений.");

        // Только площадь: прямоугольник 2:3, длинная сторона — ширина. Если окна на одной стороне, длинная сторона — она
        var areaMm2 = (long)(areaM2 * SquareMeter);
        var (longSideMm, shortSideMm) = (RoundedRoot(areaMm2 * 3 / 2), RoundedRoot(areaMm2 * 2 / 3));
        var entranceSide = apartment.EntranceSide ?? Side.South;
        List<Side> windowSides = [.. apartment.WindowSides?.Distinct() ?? Enum.GetValues<Side>().Where(s => s != entranceSide)];
        var isTurned = windowSides is [Side.East or Side.West];
        var brief = new Brief(
            PlanMode.Apartment,
            apartment.WidthMm ?? (isTurned ? shortSideMm : longSideMm),
            apartment.LengthMm ?? (isTurned ? longSideMm : shortSideMm),
            IsAssumed: hasArea,
            entranceSide,
            windowSides,
            [.. rooms.Select(r => CreateRequest(r, roomTypes.First(t => t.Code == r.Type)))]);
        return (brief, []);

        static (Brief?, IReadOnlyList<string>) Fail(string error) => (null, [error]);
    }

    /// <summary>Ошибка в списке комнат, общая для квартиры и дома, или null.</summary>
    internal static string? FindRoomError(List<RoomRequestDto> rooms, IReadOnlyList<RoomType> roomTypes)
    {
        if (rooms.Count == 0 || rooms.Contains(null!))
            return "Список rooms пуст. Не передавайте поле, чтобы взять комнаты по умолчанию.";

        var unknown = rooms.Where(r => roomTypes.All(t => t.Code != r.Type)).Select(r => r.Type).Distinct().ToList();
        return unknown.Count > 0 ? $"Неизвестный тип комнаты: {string.Join(", ", unknown)}." : null;
    }

    internal static RoomRequest CreateRequest(RoomRequestDto room, RoomType type) => new(
        type.Code,
        type.Name,
        room.Count,
        room.DesiredAreaM2 is { } areaM2 ? (long)(areaM2 * SquareMeter) : type.DefaultAreaMm2,
        IsAreaAssumed: room.DesiredAreaM2 is null,
        type.MinAreaMm2,
        type.MinWidthMm,
        type.NeedsWindow,
        room.Required);

    private static List<RoomRequestDto> GetDefaultRooms(decimal areaM2, int? residents) =>
    [
        new() { Type = RoomCodes.KitchenLiving },
        new() { Type = RoomCodes.Bedroom, Count = areaM2 switch { < 45 => 1, <= 75 => 2, _ => 3 } },
        new() { Type = RoomCodes.Bathroom },
        new() { Type = RoomCodes.Hallway },
        .. GetSecondBathroom(residents)
    ];

    /// <summary>Второй санузел для большой семьи. Он желательный: если места нет, план строится с одним.</summary>
    internal static List<RoomRequestDto> GetSecondBathroom(int? residents) =>
        residents >= ResidentsForSecondBathroom ? [new() { Type = RoomCodes.Bathroom, Required = false }] : [];

    /// <summary>Квадратный корень, округлённый до 10 мм. Подбор вместо Math.Sqrt, чтобы обойтись без double.</summary>
    internal static int RoundedRoot(long value)
    {
        var root = 0L;
        while ((root + 5) * (root + 5) <= value)
            root += 10;
        return (int)root;
    }
}
