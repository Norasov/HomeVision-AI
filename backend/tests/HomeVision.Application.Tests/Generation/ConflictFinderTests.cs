using HomeVision.Application.DTOs;
using HomeVision.Application.Generation;
using HomeVision.Domain.Planning;

namespace HomeVision.Application.Tests.Generation;

public class ConflictFinderTests
{
    [Fact]
    public void Find_StatedAreasExceedTotal_ReturnsAreaConflict()
    {
        // Arrange: те же числа, что в ПТ-24
        var brief = TestBriefs.Create(
            new ApartmentDto { WidthMm = 10_000, LengthMm = 8_000 },
            TestBriefs.Room("kitchenLiving", 1, 35), TestBriefs.Room("bedroom", 2, 20), TestBriefs.Room("hallway", 1, 8));

        // Act
        var conflict = Assert.Single(ConflictFinder.Find(brief));

        // Assert
        Assert.Equal("rooms_exceed_area", conflict.Code);
        Assert.Equal((83_000_000, 80_000_000), (conflict.RequiredMm2, conflict.AvailableMm2));
        Assert.Contains("83 м²", conflict.Message);
        Assert.Contains("80 м²", conflict.Message);
    }

    [Theory]
    [InlineData(80, true, 0)]     // ровно помещается: противоречие не доказано
    [InlineData(81, true, 1)]
    [InlineData(81, false, 0)]    // желательная комната не создаёт противоречие
    public void Find_OneBigRoom_DependsOnAreaAndRequired(int areaM2, bool required, int expected)
    {
        // Arrange
        var brief = TestBriefs.Create(
            new ApartmentDto { WidthMm = 10_000, LengthMm = 8_000 },
            TestBriefs.Room("kitchenLiving", 1, areaM2, required));

        // Act
        var conflicts = ConflictFinder.Find(brief);

        // Assert
        Assert.Equal(expected, conflicts.Count);
    }

    [Theory]
    [InlineData(6_000, 6_000, 1)]    // 36 м² меньше суммы минимумов 36,5 м²
    [InlineData(6_100, 6_000, 0)]    // 36,6 м²: желаемые 53 м² человек не просил, поэтому они не мешают
    [InlineData(7_500, 6_000, 1)]    // 45 м²: по ТЗ здесь уже две спальни, их минимумы дают 46,5 м²
    public void Find_DefaultRooms_CountsOnlyMinimums(int widthMm, int lengthMm, int expected)
    {
        // Arrange
        var brief = TestBriefs.Create(new ApartmentDto { WidthMm = widthMm, LengthMm = lengthMm });

        // Act
        var conflicts = ConflictFinder.Find(brief);

        // Assert
        Assert.Equal(expected, conflicts.Count);
    }

    [Theory]
    [InlineData(2_990, 1)]
    [InlineData(3_000, 0)]
    public void Find_NarrowApartment_ComparesWithWidestRoom(int widthMm, int expected)
    {
        // Arrange
        var brief = TestBriefs.Create(new ApartmentDto { WidthMm = widthMm, LengthMm = 20_000 });

        // Act
        var conflicts = ConflictFinder.Find(brief);

        // Assert
        Assert.Equal(expected, conflicts.Count);
        Assert.All(conflicts, c => Assert.Equal(
            ("apartment_too_narrow", 3000, widthMm), (c.Code, c.RequiredMm, c.AvailableMm)));
        Assert.All(conflicts, c => Assert.EndsWith("не может быть уже 3 м, а меньшая сторона квартиры 2,99 м.", c.Message));
    }

    // Кухне-гостиной и двум спальням нужно 3 + 2,5 + 2,5 м стены с окнами и две перегородки по 0,15 м
    [Theory]
    [InlineData(1, Side.East)]
    [InlineData(0, Side.North)]
    [InlineData(0, Side.East, Side.West)]
    public void Find_ShortWindowSides_ComparesWithRoomWidths(int expected, params Side[] windowSides)
    {
        // Arrange
        var brief = TestBriefs.Create(new ApartmentDto { WidthMm = 10_000, LengthMm = 6_500, WindowSides = [.. windowSides] });

        // Act
        var conflicts = ConflictFinder.Find(brief);

        // Assert
        Assert.Equal(expected, conflicts.Count);
        Assert.All(conflicts, c => Assert.Equal(
            ("window_sides_too_short", 8_300, 6_500), (c.Code, c.RequiredMm, c.AvailableMm)));
        Assert.All(conflicts, c => Assert.Equal(["apartment.windowSides", "rooms"], c.CanChange));
    }

    [Fact]
    public void Find_NoWindowSides_ReturnsWindowConflict()
    {
        // Arrange
        var brief = TestBriefs.Create(new ApartmentDto { TotalAreaM2 = 65, WindowSides = [] });

        // Act
        var conflict = Assert.Single(ConflictFinder.Find(brief));

        // Assert
        Assert.Equal("no_window_sides", conflict.Code);
        Assert.Equal(["apartment.windowSides"], conflict.CanChange);
    }
}
