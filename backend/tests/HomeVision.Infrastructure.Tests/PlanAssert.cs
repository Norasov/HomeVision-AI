using HomeVision.Domain.Planning;

namespace HomeVision.Infrastructure.Tests;

internal static class PlanAssert
{
    public static void Equal(Plan expected, Plan actual)
    {
        Assert.Equal(expected.Mode, actual.Mode);
        Assert.Equal(expected.HouseOffset, actual.HouseOffset);
        Assert.Equal(expected.Floors.Count, actual.Floors.Count);
        foreach (var (first, second) in expected.Floors.Zip(actual.Floors))
        {
            Assert.Equal((first.Number, first.ElevationMm, first.HeightMm), (second.Number, second.ElevationMm, second.HeightMm));
            Assert.Equal(first.Walls, second.Walls);
            Assert.Equal(first.Openings, second.Openings);
            Assert.Equal(first.Rooms, second.Rooms);
        }
    }
}
