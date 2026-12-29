using HomeVision.Application.DTOs;
using HomeVision.Domain.Entities;
using HomeVision.Domain.Planning;
using static HomeVision.Application.Generation.BriefFactory;

namespace HomeVision.Application.Generation;

/// <summary>
/// Анкета дома: проверяет связанные поля и подставляет значения по умолчанию из раздела 7.6 ТЗ.
/// Прихожую, холл и лестницу добавляет сам, если их нет: без них на второй этаж не попасть.
/// </summary>
public static class HouseBriefFactory
{
    private const int MinSiteAreaM2 = 100;
    private const int MaxSiteAreaM2 = 5000;
    private const int MinSiteSideMm = 8_000;
    private const int MinHouseAreaM2 = 30;
    private const int MaxHouseAreaM2 = 600;
    private const int MinHouseSideMm = 5_000;
    private static readonly string HouseAreaError = $"Площадь дома — от {MinHouseAreaM2} до {MaxHouseAreaM2} м².";

    public static (Brief? Brief, IReadOnlyList<string> Errors) Create(
        BriefDto dto, IReadOnlyList<RoomType> roomTypes, GenerationSettings settings)
    {
        if (dto.Site is not { } site)
            return Fail("Укажите либо площадь участка, либо его ширину и длину.");
        if (!HasAreaOrSides(site.AreaM2, site.WidthMm, site.LengthMm))
            return Fail("Укажите либо площадь участка, либо его ширину и длину.");

        var siteAreaM2 = site.AreaM2 ?? ToM2(site.WidthMm!.Value, site.LengthMm!.Value);
        if (siteAreaM2 is < MinSiteAreaM2 or > MaxSiteAreaM2)
            return Fail($"Площадь участка — от {MinSiteAreaM2} до {MaxSiteAreaM2} м².");

        // Только площадь: прямоугольник 2:3 выходит на улицу короткой стороной
        var street = site.EntranceSide ?? Side.South;
        var siteAreaMm2 = (long)(siteAreaM2 * SquareMeter);
        var (siteWidthMm, siteLengthMm) = site.AreaM2 is null
            ? (site.WidthMm!.Value, site.LengthMm!.Value)
            : AlongStreet(street, RoundedRoot(siteAreaMm2 * 2 / 3), RoundedRoot(siteAreaMm2 * 3 / 2));
        if (Math.Min(siteWidthMm, siteLengthMm) < MinSiteSideMm)
            return Fail($"Сторона участка — от {MinSiteSideMm / 1000} м.");

        var house = dto.House ?? new HouseDto();
        var hasNoSize = house is { TotalAreaM2: null, WidthMm: null, LengthMm: null };
        if (!hasNoSize && !HasAreaOrSides(house.TotalAreaM2, house.WidthMm, house.LengthMm))
            return Fail("Укажите либо площадь дома, либо его ширину и длину.");
        if (house.TotalAreaM2 is < MinHouseAreaM2 or > MaxHouseAreaM2)
            return Fail(HouseAreaError);

        var given = dto.Rooms ?? GetDefaultRooms(house.Floors, dto.Residents);
        if (FindRoomError(given, roomTypes) is { } roomError)
            return Fail(roomError);
        if (house.Floors == 1 && given.Exists(r => r.Floor == 2))
            return Fail("В доме один этаж, а для комнаты указан этаж 2.");
        if (given.Exists(r => r.Type == RoomCodes.Boiler && r.Floor == 2))
            return Fail("Котельная бывает только на первом этаже.");

        var rooms = CreateRooms(given, house.Floors, roomTypes, settings);
        var ordinary = rooms.Where(r => r.Type != RoomCodes.Stairs).ToList();
        if (ordinary.Sum(r => (long)r.Count) > MaxRoomsPerFloor * house.Floors
            || ordinary.Where(r => r.Floor is not null).GroupBy(r => r.Floor).Any(g => g.Sum(r => (long)r.Count) > MaxRoomsPerFloor))
        {
            return Fail($"На этаже может быть не больше {MaxRoomsPerFloor} помещений вместе с прихожей или холлом.");
        }

        int widthMm, lengthMm;
        if (house.WidthMm is not null)
        {
            (widthMm, lengthMm) = (house.WidthMm.Value, house.LengthMm!.Value);
        }
        else
        {
            var floorAreaMm2 = house.TotalAreaM2 is { } totalM2
                ? (long)(totalM2 * SquareMeter) / house.Floors
                : EstimateFloorArea(rooms, house.Floors);
            var shortMm = Math.Max(MinHouseSideMm, RoundedRoot(floorAreaMm2 * 2 / 3));
            var longMm = shortMm == MinHouseSideMm ? (int)(floorAreaMm2 / shortMm / 10 * 10) : RoundedRoot(floorAreaMm2 * 3 / 2);

            // Длинная сторона идёт вдоль улицы: так больше комнат выходит в прихожую.
            // Если участок узкий, дом разворачивается в глубину
            var streetMm = street is Side.South or Side.North ? siteWidthMm : siteLengthMm;
            (widthMm, lengthMm) = longMm + 2 * settings.HouseMarginMm <= streetMm
                ? AlongStreet(street, longMm, shortMm)
                : AlongStreet(street, shortMm, longMm);
        }

        if (Math.Min(widthMm, lengthMm) < MinHouseSideMm)
            return Fail($"Сторона дома — от {MinHouseSideMm / 1000} м.");

        if (house.TotalAreaM2 is null && ToM2(widthMm, lengthMm) * house.Floors is (< MinHouseAreaM2 or > MaxHouseAreaM2))
            return Fail(HouseAreaError);

        var brief = new Brief(
            PlanMode.House, widthMm, lengthMm, IsAssumed: house.WidthMm is null, street, Enum.GetValues<Side>(), rooms,
            new HouseBrief(
                house.Floors, dto.Residents, siteWidthMm, siteLengthMm, IsSiteAssumed: site.AreaM2 is not null,
                settings.HouseMarginMm, settings.DrivewayWidthMm, settings.DrivewayAreaMm2,
                CreateObjects(dto.Outdoor, settings)));
        return (brief, []);

        static (Brief?, IReadOnlyList<string>) Fail(string error) => (null, [error]);
    }

    private static bool HasAreaOrSides(decimal? areaM2, int? widthMm, int? lengthMm) =>
        areaM2 is null ? widthMm is not null && lengthMm is not null : widthMm is null && lengthMm is null;

    private static decimal ToM2(int widthMm, int lengthMm) => (long)widthMm * lengthMm / (decimal)SquareMeter;

    /// <summary>Ширина и длина на чертеже по стороне вдоль улицы и глубине.</summary>
    private static (int WidthMm, int LengthMm) AlongStreet(Side street, int alongMm, int depthMm) =>
        street is Side.South or Side.North ? (alongMm, depthMm) : (depthMm, alongMm);

    private static List<RoomRequest> CreateRooms(
        List<RoomRequestDto> given, int floors, IReadOnlyList<RoomType> roomTypes, GenerationSettings settings)
    {
        var rooms = given.ConvertAll(r => CreateRequest(r, FindType(r.Type!)) with { Floor = r.Floor ?? GetUsualFloor(r.Type!, floors) });
        AddCenter(RoomCodes.Hallway, 1);
        if (floors == 1)
            return rooms;

        AddCenter(RoomCodes.Hall, 2);
        var stairsMm2 = (long)settings.StairsWidthMm * settings.StairsLengthMm;
        rooms.AddRange(Enumerable.Range(1, floors).Select(floor => new RoomRequest(
            RoomCodes.Stairs, "Лестница", Count: 1, stairsMm2, IsAreaAssumed: true, stairsMm2, settings.StairsWidthMm,
            NeedsWindow: false, Required: true, floor)));
        return rooms;

        RoomType FindType(string code) => roomTypes.First(t => t.Code == code);

        // Через прихожую и холл проходят все пути, поэтому они обязательны, даже если человек отметил иначе
        void AddCenter(string type, int floor)
        {
            var index = rooms.FindIndex(r => r.Type == type && r.Floor == floor);
            if (index >= 0)
                rooms[index] = rooms[index] with { Required = true };
            else
                rooms.Add(CreateRequest(new RoomRequestDto { Type = type }, FindType(type)) with { Floor = floor });
        }
    }

    /// <summary>Общие комнаты, прихожая, туалет и котельная по умолчанию на первом этаже, холл на втором, остальные — на любом.</summary>
    private static int? GetUsualFloor(string type, int floors) => type switch
    {
        _ when floors == 1 => 1,
        RoomCodes.Hallway or RoomCodes.Toilet or RoomCodes.Boiler => 1,
        RoomCodes.Hall => 2,
        _ => RoomCodes.Common.Contains(type) ? 1 : null
    };

    private static List<RoomRequestDto> GetDefaultRooms(int floors, int? residents)
    {
        List<RoomRequestDto> rooms =
        [
            new() { Type = RoomCodes.Living },
            new() { Type = RoomCodes.KitchenDining },
            new() { Type = RoomCodes.Bedroom, Count = 3 },
            new() { Type = RoomCodes.Bathroom, Floor = 1 },
            new() { Type = RoomCodes.Hallway }
        ];
        if (floors == 2)
            rooms.Add(new() { Type = RoomCodes.Bathroom, Floor = 2 });
        else
            rooms.AddRange(GetSecondBathroom(residents));
        return rooms;
    }

    /// <summary>Сумма желаемых площадей и 15 % на стены. У двух этажей размер один, поэтому берётся более занятый.</summary>
    private static long EstimateFloorArea(List<RoomRequest> rooms, int floors)
    {
        var averageMm2 = rooms.Sum(GetAreaMm2) / floors;
        var largestMm2 = rooms.Where(r => r.Floor is not null).GroupBy(r => r.Floor).Max(g => g.Sum(GetAreaMm2));
        return Math.Max(MinHouseAreaM2 * SquareMeter, Math.Max(averageMm2, largestMm2) * 115 / 100);

        static long GetAreaMm2(RoomRequest room) => room.Count * room.DesiredAreaMm2;
    }

    private static List<SiteObjectRequest> CreateObjects(OutdoorDto? outdoor, GenerationSettings settings)
    {
        var objects = new List<SiteObjectRequest>();
        AddParking(SiteObjectType.Garage, outdoor?.GarageSpaces, settings.GarageWidthMm);
        AddParking(SiteObjectType.Canopy, outdoor?.CanopySpaces, settings.CanopyWidthMm);
        AddSized(SiteObjectType.Terrace, outdoor?.Terrace, settings.TerraceWidthMm, settings.TerraceLengthMm, 0);
        AddSized(SiteObjectType.Pool, outdoor?.Pool, settings.PoolWidthMm, settings.PoolLengthMm, settings.PoolMarginMm);
        return objects;

        void AddParking(SiteObjectType type, SpacesDto? spaces, int spaceWidthMm)
        {
            if (spaces is { Value: > 0 })
                objects.Add(new SiteObjectRequest(type, spaces.Value * spaceWidthMm, settings.ParkingLengthMm, 0, spaces.Required));
        }

        void AddSized(SiteObjectType type, SizedObjectDto? size, int widthMm, int lengthMm, int marginMm)
        {
            if (size is not null)
                objects.Add(new SiteObjectRequest(type, size.WidthMm ?? widthMm, size.LengthMm ?? lengthMm, marginMm, size.Required));
        }
    }
}
