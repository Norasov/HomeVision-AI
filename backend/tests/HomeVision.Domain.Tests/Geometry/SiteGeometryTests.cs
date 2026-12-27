using HomeVision.Domain.Geometry;

namespace HomeVision.Domain.Tests.Geometry;

public class SiteGeometryTests
{
    [Fact]
    public void GetHouse_TestHouse_ReturnsOuterFacesOnSite()
    {
        // Arrange
        var plan = TestHouse.Create();

        // Act
        var house = SiteGeometry.GetHouse(plan);

        // Assert
        Assert.Equal(new Area(1_000, 5_000, 8_600, 6_600), house);
    }

    [Fact]
    public void GetGardenMm2_TestHouse_ReturnsSiteWithoutObjects()
    {
        // Arrange
        var plan = TestHouse.Create();

        // Act
        var garden = SiteGeometry.GetGardenMm2(plan);

        // Assert: 400 м² минус дом 56,76, гараж 21, въезд 21 и бассейн с проходом 49
        Assert.Equal(252_240_000, garden);
    }
}
