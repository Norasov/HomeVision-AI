using HomeVision.Domain.Planning;

namespace HomeVision.Domain.Tests.Planning;

public class WallTests
{
    // ПТ-05
    [Theory]
    [InlineData(0)]
    [InlineData(-150)]
    [InlineData(151)]
    public void CreateWall_InvalidThickness_ReturnsError(int thicknessMm)
    {
        // Arrange
        var from = new Node("N1", 0, 0);
        var to = new Node("N2", 4000, 0);

        // Act
        var result = Wall.Create("W1", from, to, thicknessMm, heightMm: 2800);

        // Assert
        Assert.False(result.IsValid);
        Assert.Equal("Г-07", result.Violation?.Code);
    }

    [Theory]
    [InlineData(4000, 0, 4000)]
    [InlineData(-4000, 0, 4000)]
    [InlineData(0, 3000, 3000)]
    public void CreateWall_AxisAlignedNodes_ReturnsWallWithLength(int toX, int toY, int expectedLengthMm)
    {
        // Arrange
        var from = new Node("N1", 0, 0);
        var to = new Node("N2", toX, toY);

        // Act
        var result = Wall.Create("W1", from, to, thicknessMm: 150, heightMm: 2800);

        // Assert
        Assert.True(result.IsValid);
        Assert.Equal(expectedLengthMm, result.Value.LengthMm);
    }

    [Fact]
    public void CreateWall_DiagonalNodes_ReturnsError()
    {
        // Arrange
        var from = new Node("N1", 0, 0);
        var to = new Node("N2", 4000, 1);

        // Act
        var result = Wall.Create("W1", from, to, thicknessMm: 150, heightMm: 2800);

        // Assert
        Assert.Equal("Г-06", result.Violation?.Code);
    }

    [Fact]
    public void CreateWall_ZeroLength_ReturnsError()
    {
        // Arrange
        var from = new Node("N1", 1000, 2000);
        var to = new Node("N2", 1000, 2000);

        // Act
        var result = Wall.Create("W1", from, to, thicknessMm: 150, heightMm: 2800);

        // Assert
        Assert.Equal("Г-10", result.Violation?.Code);
    }

    [Fact]
    public void CreateWall_ZeroHeight_ReturnsError()
    {
        // Arrange
        var from = new Node("N1", 0, 0);
        var to = new Node("N2", 4000, 0);

        // Act
        var result = Wall.Create("W1", from, to, thicknessMm: 150, heightMm: 0);

        // Assert
        Assert.False(result.IsValid);
    }
}
