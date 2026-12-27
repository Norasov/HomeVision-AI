using HomeVision.Application.DTOs;
using HomeVision.Application.Generation;

namespace HomeVision.Application.Tests.Generation;

public class HouseConflictTests
{
    // ПТ-23
    [Theory]
    [InlineData(10_000, 30_000, "house_wider_than_site", 14_000)]
    [InlineData(30_000, 16_990, "house_longer_than_site", 17_000)]
    [InlineData(14_000, 17_000, null, 0)]    // ровно с отступами
    public void Find_HouseAndSite_ComparesSidesWithMargins(int siteWidthMm, int siteLengthMm, string? code, int requiredMm)
    {
        // Arrange
        var brief = TestBriefs.CreateHouse(new BriefDto
        {
            Site = new SiteDto { WidthMm = siteWidthMm, LengthMm = siteLengthMm },
            House = new HouseDto { WidthMm = 12_000, LengthMm = 15_000 }
        });

        // Act
        var conflicts = ConflictFinder.Find(brief);

        // Assert
        Assert.Equal(code is null ? 0 : 1, conflicts.Count);
        Assert.All(conflicts, c => Assert.Equal((code, requiredMm), (c.Code, c.RequiredMm!.Value)));
    }

    // ПТ-24
    [Theory]
    [InlineData(8, 1)]
    [InlineData(5, 0)]    // ровно 80 м²: противоречие не доказано
    public void Find_RoomsOnFloor_ComparesWithFloorArea(int hallwayM2, int expected)
    {
        // Arrange
        var brief = TestBriefs.CreateHouse(new BriefDto
        {
            Site = new SiteDto { WidthMm = 20_000, LengthMm = 30_000 },
            House = new HouseDto { WidthMm = 10_000, LengthMm = 8_000 },
            Rooms =
            [
                TestBriefs.HouseRoom("kitchenLiving", 35), TestBriefs.HouseRoom("bedroom", 20, count: 2),
                TestBriefs.HouseRoom("hallway", hallwayM2)
            ]
        });

        // Act
        var conflicts = ConflictFinder.Find(brief);

        // Assert
        Assert.Equal(expected, conflicts.Count);
        Assert.All(conflicts, c => Assert.Equal(
            ("rooms_exceed_area", 83_000_000L, 80_000_000L), (c.Code, c.RequiredMm2!.Value, c.AvailableMm2!.Value)));
    }

    [Fact]
    public void Find_SecondFloorOverloaded_NamesThatFloor()
    {
        // Arrange: на первом этаже место есть, но комнаты привязаны ко второму
        var brief = TestBriefs.CreateHouse(new BriefDto
        {
            Site = new SiteDto { AreaM2 = 600 },
            House = new HouseDto { Floors = 2, WidthMm = 10_000, LengthMm = 8_000 },
            Rooms = [TestBriefs.HouseRoom("living"), TestBriefs.HouseRoom("bedroom", 25, floor: 2, count: 3)]
        });

        // Act
        var conflict = Assert.Single(ConflictFinder.Find(brief));

        // Assert: 75 м² спален и 8 м² лестницы
        Assert.Equal(83_000_000, conflict.RequiredMm2);
        Assert.Contains("этаже 2", conflict.Message);
    }

    [Fact]
    public void Find_FreeRoomsLargerThanBothFloors_ReturnsConflict()
    {
        // Arrange: у спален нет этажа, поэтому переполнен не один этаж, а весь дом
        var brief = TestBriefs.CreateHouse(new BriefDto
        {
            Site = new SiteDto { AreaM2 = 600 },
            House = new HouseDto { Floors = 2, WidthMm = 10_000, LengthMm = 8_000 },
            Rooms = [TestBriefs.HouseRoom("bedroom", 25, count: 6)]
        });

        // Act
        var conflict = Assert.Single(ConflictFinder.Find(brief));

        // Assert: 150 м² спален, две лестницы по 8 и прихожая 3
        Assert.Equal((169_000_000, 160_000_000), (conflict.RequiredMm2, conflict.AvailableMm2));
    }

    // ПТ-25
    [Theory]
    [InlineData(15_000, true, 1)]
    [InlineData(15_450, true, 0)]     // ровно 309 м²
    [InlineData(15_000, false, 0)]    // желательный бассейн противоречия не создаёт
    public void Find_SiteObjects_ComparesSumWithSiteArea(int siteLengthMm, bool isPoolRequired, int expected)
    {
        // Arrange
        var brief = TestBriefs.CreateHouse(new BriefDto
        {
            Site = new SiteDto { WidthMm = 20_000, LengthMm = siteLengthMm },
            House = new HouseDto { WidthMm = 16_000, LengthMm = 10_000 },
            Outdoor = new OutdoorDto
            {
                GarageSpaces = new SpacesDto { Value = 2 },
                Pool = new SizedObjectDto { Required = isPoolRequired }
            }
        });

        // Act
        var conflicts = ConflictFinder.Find(brief);

        // Assert
        Assert.Equal(expected, conflicts.Count);
        Assert.All(conflicts, c =>
        {
            Assert.Equal(("objects_exceed_site", 309_000_000L, 300_000_000L), (c.Code, c.RequiredMm2!.Value, c.AvailableMm2!.Value));
            Assert.Contains("дом 160, гараж 42, бассейн с проходом 77, въезд 30", c.Message);
        });
    }

    [Theory]
    [InlineData(9_000, 0)]     // с проходом ровно 12 м, как участок
    [InlineData(9_010, 1)]
    public void Find_PoolLargerThanSite_ReturnsConflict(int poolLengthMm, int expected)
    {
        // Arrange
        var brief = TestBriefs.CreateHouse(new BriefDto
        {
            Site = new SiteDto { WidthMm = 12_000, LengthMm = 40_000 },
            House = new HouseDto { WidthMm = 8_000, LengthMm = 10_000 },
            Outdoor = new OutdoorDto { Pool = new SizedObjectDto { WidthMm = poolLengthMm, LengthMm = poolLengthMm } }
        });

        // Act
        var conflicts = ConflictFinder.Find(brief);

        // Assert
        Assert.Equal(expected, conflicts.Count);
        Assert.All(conflicts, c => Assert.Equal("object_wider_than_site", c.Code));
    }
}
