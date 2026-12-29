using HomeVision.Application.DTOs;
using HomeVision.Application.Generation;
using HomeVision.Domain.Planning;

namespace HomeVision.Application.Tests.Generation;

public class HouseBriefFactoryTests
{
    [Fact]
    public void Create_ControlHouse_KeepsRequestAndAddsMissingRooms()
    {
        // Arrange, Act
        var brief = TestBriefs.CreateHouse(TestBriefs.ControlHouse());

        // Assert: 100 м² на этаж, прямоугольник 2:3 длинной стороной вдоль улицы
        Assert.Equal((12_250, 8_160, true), (brief.WidthMm, brief.LengthMm, brief.IsAssumed));
        Assert.Equal((2, 7, 20_000, 30_000, false),
            (brief.House!.Floors, brief.House.Residents, brief.House.SiteWidthMm, brief.House.SiteLengthMm, brief.House.IsSiteAssumed));
        Assert.Equal(
            [("hall", 2), ("stairs", 1), ("stairs", 2)],
            brief.Rooms.Skip(9).Select(r => (r.Type, r.Floor!.Value)));
        Assert.Equal(
            [
                new SiteObjectRequest(SiteObjectType.Garage, 3_500, 6_000, 0, true),
                new SiteObjectRequest(SiteObjectType.Canopy, 3_000, 6_000, 0, true),
                new SiteObjectRequest(SiteObjectType.Terrace, 6_000, 3_000, 0, false),
                new SiteObjectRequest(SiteObjectType.Pool, 4_000, 8_000, 1_500, false)
            ],
            brief.House.Objects);
    }

    [Theory]
    [InlineData(Side.South, 20_000, 30_000)]
    [InlineData(Side.East, 30_000, 20_000)]
    public void Create_SiteAreaOnly_PutsShortSideAlongStreet(Side street, int widthMm, int lengthMm)
    {
        // Arrange, Act
        var brief = TestBriefs.CreateHouse(new BriefDto { Site = new SiteDto { AreaM2 = 600, EntranceSide = street } });

        // Assert
        Assert.Equal((widthMm, lengthMm, true), (brief.House!.SiteWidthMm, brief.House.SiteLengthMm, brief.House.IsSiteAssumed));
        Assert.Equal(street, brief.EntranceSide);
    }

    [Fact]
    public void Create_WideHouseOnNarrowSite_TurnsLongSideAwayFromStreet()
    {
        // Arrange, Act: 12,25 м и отступы не помещаются на 12 м, а 8,16 м помещаются
        var brief = TestBriefs.CreateHouse(new BriefDto
        {
            Site = new SiteDto { WidthMm = 12_000, LengthMm = 30_000 },
            House = new HouseDto { TotalAreaM2 = 100 }
        });

        // Assert
        Assert.Equal((8_160, 12_250), (brief.WidthMm, brief.LengthMm));
    }

    [Fact]
    public void Create_SmallHouse_KeepsMinimumSide()
    {
        // Arrange, Act: прямоугольник 2:3 дал бы сторону 4,47 м
        var brief = TestBriefs.CreateHouse(new BriefDto { Site = new SiteDto { AreaM2 = 600 }, House = new HouseDto { TotalAreaM2 = 30 } });

        // Assert
        Assert.Equal((6_000, 5_000), (brief.WidthMm, brief.LengthMm));
    }

    [Theory]
    [InlineData(1, new[] { "living", "kitchenDining", "bedroom", "bathroom", "hallway" })]
    [InlineData(2, new[] { "living", "kitchenDining", "bedroom", "bathroom", "hallway", "bathroom", "hall", "stairs", "stairs" })]
    public void Create_WithoutRooms_AddsDefaultSet(int floors, string[] expected)
    {
        // Arrange, Act
        var brief = TestBriefs.CreateHouse(new BriefDto { Site = new SiteDto { AreaM2 = 600 }, House = new HouseDto { Floors = floors } });

        // Assert
        Assert.Equal(expected, brief.Rooms.Select(r => r.Type));
        Assert.Equal(3, brief.Rooms.Single(r => r.Type == "bedroom").Count);
        Assert.Equal(floors == 1 ? 1 : null, brief.Rooms.Single(r => r.Type == "bedroom").Floor);
    }

    // В двухэтажном доме санузел и так есть на каждом этаже
    [Theory]
    [InlineData(1, 3, new[] { true })]
    [InlineData(1, 4, new[] { true, false })]
    [InlineData(2, 4, new[] { true, true })]
    public void Create_WithoutRooms_AddsSecondBathroomForFourResidents(int floors, int residents, bool[] required)
    {
        // Arrange, Act
        var brief = TestBriefs.CreateHouse(new BriefDto
        {
            Site = new SiteDto { AreaM2 = 600 },
            House = new HouseDto { Floors = floors, TotalAreaM2 = 120 * floors },
            Residents = residents
        });

        // Assert
        Assert.Equal(required, brief.Rooms.Where(r => r.Type == "bathroom").Select(r => r.Required));
    }

    [Fact]
    public void Create_ToiletAndBoilerWithoutFloor_GoToFirstFloor()
    {
        // Arrange, Act
        var brief = TestBriefs.CreateHouse(new BriefDto
        {
            Site = new SiteDto { AreaM2 = 600 },
            House = new HouseDto { Floors = 2, TotalAreaM2 = 200 },
            Rooms = [TestBriefs.HouseRoom("toilet"), TestBriefs.HouseRoom("boiler")]
        });

        // Assert
        Assert.All(brief.Rooms.Take(2), r => Assert.Equal(1, r.Floor));
    }

    [Fact]
    public void Create_UnknownHouseArea_AddsFifteenPercentToRooms()
    {
        // Arrange, Act: 18 + 30 + 3 × 15 + 5 + 7 = 105 м², вместе со стенами 120,75
        var brief = TestBriefs.CreateHouse(new BriefDto { Site = new SiteDto { AreaM2 = 600 } });

        // Assert
        Assert.Equal((13_460, 8_970, true), (brief.WidthMm, brief.LengthMm, brief.IsAssumed));
    }

    [Fact]
    public void Create_ParkingWithZeroSpaces_IsNotAdded()
    {
        // Arrange, Act
        var brief = TestBriefs.CreateHouse(new BriefDto
        {
            Site = new SiteDto { AreaM2 = 600 },
            Outdoor = new OutdoorDto { GarageSpaces = new SpacesDto { Value = 0 }, CanopySpaces = new SpacesDto { Value = 2 } }
        });

        // Assert
        Assert.Equal((SiteObjectType.Canopy, 6_000), (Assert.Single(brief.House!.Objects).Type, brief.House.Objects[0].WidthMm));
    }

    public static TheoryData<string, BriefDto> InvalidBriefs => new()
    {
        { "либо площадь участка", new BriefDto() },
        { "либо площадь участка", new BriefDto { Site = new SiteDto { AreaM2 = 600, WidthMm = 20_000, LengthMm = 30_000 } } },
        { "Площадь участка", new BriefDto { Site = new SiteDto { AreaM2 = 99 } } },
        { "Площадь участка", new BriefDto { Site = new SiteDto { AreaM2 = 5_001 } } },
        { "Сторона участка — от 8 м.", new BriefDto { Site = new SiteDto { WidthMm = 7_990, LengthMm = 30_000 } } },
        { "либо площадь дома", WithHouse(new HouseDto { WidthMm = 10_000 }) },
        { "Площадь дома", WithHouse(new HouseDto { TotalAreaM2 = 29 }) },
        { "Площадь дома", WithHouse(new HouseDto { TotalAreaM2 = decimal.MaxValue }) },
        { "Площадь дома", WithHouse(new HouseDto { Floors = 2, WidthMm = 20_000, LengthMm = 15_010 }) },
        { "Сторона дома — от 5 м.", WithHouse(new HouseDto { WidthMm = 4_990, LengthMm = 10_000 }) },
        { "Сторона дома", WithHouse(new HouseDto { Floors = 2, TotalAreaM2 = 30 }) },
        { "Неизвестный тип", WithRooms(TestBriefs.HouseRoom("cinema")) },
        { "Неизвестный тип", WithRooms(TestBriefs.HouseRoom("stairs")) },
        { "этаж 2", WithRooms(TestBriefs.HouseRoom("bedroom", floor: 2)) },
        { "только на первом этаже", WithRooms(TestBriefs.HouseRoom("boiler", floor: 2)) with { House = new HouseDto { Floors = 2 } } },
        { "не больше 15", WithRooms(TestBriefs.HouseRoom("bedroom", floor: 1, count: 15)) }    // шестнадцатая — прихожая
    };

    [Theory]
    [MemberData(nameof(InvalidBriefs))]
    public void Create_InvalidBrief_ReturnsError(string expected, BriefDto dto)
    {
        // Arrange, Act
        var (brief, errors) = HouseBriefFactory.Create(dto, TestBriefs.RoomTypes, new GenerationSettings());

        // Assert
        Assert.Null(brief);
        Assert.Contains(expected, Assert.Single(errors));
    }

    private static BriefDto WithHouse(HouseDto house) => new() { Site = new SiteDto { AreaM2 = 600 }, House = house };

    private static BriefDto WithRooms(params RoomRequestDto[] rooms) =>
        new() { Site = new SiteDto { AreaM2 = 600 }, Rooms = [.. rooms] };
}
