using HomeVision.Domain.Geometry;
using HomeVision.Domain.Planning;

namespace HomeVision.Domain.Tests.Geometry;

public class ContourTests
{
    // Буква «Г»: прямоугольник 4000 × 3000 без правого нижнего угла 2000 × 1000
    private static readonly Contour LShape = new(
    [
        new(0, 0), new(4000, 0), new(4000, 2000), new(2000, 2000), new(2000, 3000), new(0, 3000)
    ]);

    [Fact]
    public void AreaMm2_LShape_ReturnsExactArea()
    {
        // Arrange
        var contour = LShape;

        // Act
        var area = contour.AreaMm2;

        // Assert
        Assert.Equal(10_000_000, area);
    }

    [Fact]
    public void AreaMm2_AreaLargerThanInt_DoesNotOverflow()
    {
        // Arrange
        var contour = new Contour([new(0, 0), new(100_000, 0), new(100_000, 100_000), new(0, 100_000)]);

        // Act
        var area = contour.AreaMm2;

        // Assert
        Assert.Equal(10_000_000_000, area);
    }

    [Theory]
    [InlineData(1000, 1000, true)]
    [InlineData(1000, 2000, true)]      // на уровне внутреннего угла
    [InlineData(3000, 2500, false)]     // в вырезе
    [InlineData(-1, 1000, false)]
    [InlineData(5000, 1000, false)]
    [InlineData(0, 1000, false)]        // на левой границе
    [InlineData(4000, 1000, false)]     // на правой границе
    [InlineData(1000, 0, false)]        // на верхней границе
    [InlineData(3000, 2000, false)]     // на границе выреза
    public void Contains_Point_ReturnsTrueOnlyStrictlyInside(int x, int y, bool expected)
    {
        // Arrange
        var point = new Point(x, y);

        // Act
        var result = LShape.Contains(point);

        // Assert
        Assert.Equal(expected, result);
    }
}
