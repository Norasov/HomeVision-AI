using HomeVision.Application.Generation;

namespace HomeVision.Application.Tests.Generation;

public class SplitMix64Tests
{
    [Fact]
    public void Next_KnownSeed_ReturnsReferenceSequence()
    {
        // Arrange: опубликованный эталон алгоритма для seed 1234567
        var random = new SplitMix64(1234567);

        // Act
        ulong[] actual = [random.Next(), random.Next(), random.Next()];

        // Assert
        Assert.Equal([6457827717110365317, 3203168211198807973, 9817491932198370423], actual);
    }

    [Fact]
    public void Next_WithLimit_StaysInRangeAndUsesAllValues()
    {
        // Arrange
        var random = new SplitMix64(-5);

        // Act
        var values = Enumerable.Range(0, 1000).Select(_ => random.Next(3)).Distinct().Order();

        // Assert
        Assert.Equal([0, 1, 2], values);
    }

    [Fact]
    public void GetCandidateSeed_DifferentIndexes_ReturnsDifferentSeeds()
    {
        // Arrange, Act
        var seeds = Enumerable.Range(0, 1000).Select(i => SplitMix64.GetCandidateSeed(42, i));

        // Assert
        Assert.Equal(1000, seeds.Distinct().Count());
    }
}
