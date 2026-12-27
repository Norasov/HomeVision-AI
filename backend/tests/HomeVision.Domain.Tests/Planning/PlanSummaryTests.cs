using HomeVision.Domain.Planning;

namespace HomeVision.Domain.Tests.Planning;

public class PlanSummaryTests
{
    // Приложение А: 65 м², спальня и детская
    [Fact]
    public void Create_ControlApartment_UsesInnerSizes()
    {
        // Arrange, Act
        var summary = PlanSummary.Create(ControlApartment.Create());

        // Assert
        Assert.Equal(new PlanSummary(65_000_000, 10_000, 6_500, Floors: 1, Bedrooms: 2, HasGarage: false, HasPool: false), summary);
    }

    // Дом 8,6 × 6,6 м по наружным граням, два этажа
    [Fact]
    public void Create_TwoFloorHouse_UsesOuterSizesAndSumsFloors()
    {
        // Arrange, Act
        var summary = PlanSummary.Create(TestHouse.Create());

        // Assert
        Assert.Equal(new PlanSummary(2 * 56_760_000, 8_600, 6_600, Floors: 2, Bedrooms: 1, HasGarage: true, HasPool: true), summary);
    }

    [Fact]
    public void Create_HouseWithoutObjects_HasNoGarageAndPool()
    {
        // Arrange, Act
        var summary = PlanSummary.Create(TestHouse.WithObjects());

        // Assert
        Assert.Equal((false, false), (summary.HasGarage, summary.HasPool));
    }
}
