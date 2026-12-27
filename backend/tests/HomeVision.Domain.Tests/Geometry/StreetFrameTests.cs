using HomeVision.Domain.Geometry;
using HomeVision.Domain.Planning;

namespace HomeVision.Domain.Tests.Geometry;

public class StreetFrameTests
{
    // Участок 20 × 30 м, прямоугольник 2 × 3 м стоит в метре от западной границы и в пяти от северной
    [Theory]
    [InlineData(Side.South, 1_000, 5_000, 2_000, 3_000)]
    [InlineData(Side.North, 1_000, 22_000, 2_000, 3_000)]
    [InlineData(Side.East, 5_000, 1_000, 3_000, 2_000)]
    [InlineData(Side.West, 5_000, 17_000, 3_000, 2_000)]
    public void ToFrame_StreetSide_TurnsStreetToBottom(Side side, int x, int y, int widthMm, int lengthMm)
    {
        // Arrange
        var frame = new StreetFrame(side, 20_000, 30_000);
        var area = new Area(1_000, 5_000, 2_000, 3_000);

        // Act
        var turned = frame.ToFrame(area);

        // Assert
        Assert.Equal(new Area(x, y, widthMm, lengthMm), turned);
        Assert.Equal(area, frame.FromFrame(turned));
    }
}
