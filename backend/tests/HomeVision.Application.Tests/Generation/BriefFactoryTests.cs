using HomeVision.Application.DTOs;
using HomeVision.Application.Generation;
using HomeVision.Domain.Planning;

namespace HomeVision.Application.Tests.Generation;

public class BriefFactoryTests
{
    [Theory]
    [InlineData(65, 9870, 6580)]
    [InlineData(24, 6000, 4000)]    // стороны 2:3 без остатка
    public void CreateApartment_OnlyArea_AssumesTwoToThreeRectangle(int areaM2, int widthMm, int lengthMm)
    {
        // Arrange, Act
        var brief = TestBriefs.FromArea(areaM2);

        // Assert
        Assert.Equal((widthMm, lengthMm, true), (brief.WidthMm, brief.LengthMm, brief.IsAssumed));
        Assert.Equal(Side.South, brief.EntranceSide);
        Assert.Equal([Side.North, Side.East, Side.West], brief.WindowSides);
    }

    // Все комнаты с окнами стоят вдоль одной стены, поэтому к ней повёрнута длинная сторона
    [Theory]
    [InlineData(9_870, 6_580, Side.North)]
    [InlineData(6_580, 9_870, Side.East)]
    [InlineData(6_580, 9_870, Side.West)]
    [InlineData(9_870, 6_580, Side.East, Side.West)]
    public void CreateApartment_OnlyArea_TurnsLongSideToSingleWindowSide(int widthMm, int lengthMm, params Side[] windowSides)
    {
        // Arrange, Act
        var brief = TestBriefs.Create(new ApartmentDto { TotalAreaM2 = 65, WindowSides = [.. windowSides] });

        // Assert
        Assert.Equal((widthMm, lengthMm), (brief.WidthMm, brief.LengthMm));
    }

    [Fact]
    public void CreateApartment_BothSides_KeepsThemAsGiven()
    {
        // Arrange, Act
        var brief = TestBriefs.Create(new ApartmentDto
        {
            WidthMm = 10_000,
            LengthMm = 6_500,
            EntranceSide = Side.West,
            WindowSides = [Side.North, Side.North]
        });

        // Assert
        Assert.Equal((10_000, 6_500, false), (brief.WidthMm, brief.LengthMm, brief.IsAssumed));
        Assert.Equal(Side.West, brief.EntranceSide);
        Assert.Equal([Side.North], brief.WindowSides);
    }

    [Theory]
    [InlineData(44.9, 1)]
    [InlineData(45, 2)]
    [InlineData(75, 2)]
    [InlineData(75.1, 3)]
    public void CreateApartment_WithoutRooms_AddsDefaultSetByArea(double areaM2, int bedrooms)
    {
        // Arrange, Act
        var brief = TestBriefs.FromArea((decimal)areaM2);

        // Assert
        Assert.Equal(
            [("kitchenLiving", 1), ("bedroom", bedrooms), ("bathroom", 1), ("hallway", 1)],
            brief.Rooms.Select(r => (r.Type, r.Count)));
        Assert.All(brief.Rooms, r => Assert.True(r.IsAreaAssumed && r.Required));
    }

    // Второй санузел желательный: в маленькой квартире план строится с одним
    [Theory]
    [InlineData(null, new[] { true })]
    [InlineData(3, new[] { true })]
    [InlineData(4, new[] { true, false })]
    [InlineData(15, new[] { true, false })]
    public void CreateApartment_WithoutRooms_AddsSecondBathroomForFourResidents(int? residents, bool[] required)
    {
        // Arrange, Act
        var brief = TestBriefs.CreateDefault(65, residents);

        // Assert
        Assert.Equal(required, brief.Rooms.Where(r => r.Type == "bathroom").Select(r => r.Required));
    }

    [Fact]
    public void CreateApartment_FourResidentsWithRooms_KeepsRoomsAsGiven()
    {
        // Arrange
        var dto = WithRooms(TestBriefs.Room("bedroom"), TestBriefs.Room("bathroom")) with { Residents = 4 };

        // Act
        var (brief, _) = BriefFactory.CreateApartment(dto, TestBriefs.RoomTypes);

        // Assert
        Assert.Equal([("bedroom", 1), ("bathroom", 1)], brief!.Rooms.Select(r => (r.Type, r.Count)));
    }

    [Fact]
    public void CreateApartment_RoomWithArea_CopiesMinimumsFromRoomType()
    {
        // Arrange, Act
        var brief = TestBriefs.FromArea(65, Side.South, TestBriefs.Room("bedroom", 2, 12.5m, required: false));

        // Assert
        var expected = new RoomRequest("bedroom", "Спальня", 2, 12_500_000, false, 10_000_000, 2500, true, false);
        Assert.Equal(expected, Assert.Single(brief.Rooms));
    }

    public static TheoryData<BriefDto, string> InvalidBriefs => new()
    {
        { new BriefDto(), "площадь квартиры" },
        { WithApartment(new ApartmentDto()), "площадь квартиры" },
        { WithApartment(new ApartmentDto { WidthMm = 5000 }), "площадь квартиры" },
        { WithApartment(new ApartmentDto { TotalAreaM2 = 50, WidthMm = 5000, LengthMm = 10_000 }), "площадь квартиры" },
        { WithApartment(new ApartmentDto { TotalAreaM2 = 19.9m }), "от 20 до 300" },
        { WithApartment(new ApartmentDto { TotalAreaM2 = decimal.MaxValue }), "от 20 до 300" },
        { WithApartment(new ApartmentDto { WidthMm = int.MaxValue, LengthMm = int.MaxValue }), "от 20 до 300" },
        { WithRooms(TestBriefs.Room("castle")), "castle" },
        { WithRooms(TestBriefs.Room("bedroom", 8), TestBriefs.Room("children", 8)), "15" },
        { WithRooms(TestBriefs.Room("boiler")), "только в доме" },
        { WithRooms(), "rooms" },
        { WithRooms([null!]), "rooms" }
    };

    [Theory]
    [MemberData(nameof(InvalidBriefs))]
    public void CreateApartment_InvalidBrief_ReturnsError(BriefDto dto, string expected)
    {
        // Arrange, Act
        var (brief, errors) = BriefFactory.CreateApartment(dto, TestBriefs.RoomTypes);

        // Assert
        Assert.Null(brief);
        Assert.Contains(expected, Assert.Single(errors));
    }

    private static BriefDto WithApartment(ApartmentDto apartment) => new() { Apartment = apartment };

    private static BriefDto WithRooms(params RoomRequestDto[] rooms) =>
        new() { Apartment = new ApartmentDto { TotalAreaM2 = 65 }, Rooms = [.. rooms] };
}
