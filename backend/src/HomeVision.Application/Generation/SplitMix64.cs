namespace HomeVision.Application.Generation;

/// <summary>
/// Генератор случайных чисел SplitMix64 (ПВ-03). System.Random не годится: его последовательность
/// может измениться в новой версии .NET, и сохранённый seed дал бы другой план.
/// </summary>
public sealed class SplitMix64(long seed)
{
    private const ulong Step = 0x9E3779B97F4A7C15;

    private ulong _state = (ulong)seed;

    public ulong Next()
    {
        _state += Step;
        var z = _state;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EB;
        return z ^ (z >> 31);
    }

    /// <summary>Число от 0 до maxExclusive − 1.</summary>
    public int Next(int maxExclusive) => (int)(Next() % (ulong)maxExclusive);

    /// <summary>Число от min до maxExclusive − 1.</summary>
    public int Next(int min, int maxExclusive) => min + Next(maxExclusive - min);

    /// <summary>Seed кандидата зависит только от общего seed и номера, поэтому кандидатов можно строить параллельно (ПВ-06).</summary>
    public static long GetCandidateSeed(long seed, int index) =>
        (long)new SplitMix64(unchecked(seed + (long)Step * index)).Next();
}
