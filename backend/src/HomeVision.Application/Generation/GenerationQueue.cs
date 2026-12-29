namespace HomeVision.Application.Generation;

/// <summary>
/// Не даёт запускам отнимать процессор друг у друга: иначе при наплыве людей все они упёрлись бы в предел времени.
/// Одна на всё приложение.
/// </summary>
public sealed class GenerationQueue(int slots, TimeSpan maxWait)
{
    private readonly SemaphoreSlim _slots = new(slots);

    /// <summary>Ждёт свободного места и запускает генератор. Возвращает null, если место не освободилось.</summary>
    public async Task<GenerationResult?> RunAsync(Func<GenerationResult> generate, CancellationToken cancellationToken)
    {
        if (!await _slots.WaitAsync(maxWait, cancellationToken))
            return null;

        try
        {
            return generate();
        }
        finally
        {
            _slots.Release();
        }
    }
}
