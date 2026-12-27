using HomeVision.Domain.Entities;

namespace HomeVision.Application.Interfaces;

public interface IGenerationRunRepository
{
    Task AddAsync(GenerationRun run, CancellationToken cancellationToken);

    Task<GenerationRun?> FindAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Удаляет запуски старше указанного времени, на которые не ссылается ни одна версия проекта. Возвращает их число.</summary>
    Task<int> DeleteUnusedAsync(DateTime createdBefore, CancellationToken cancellationToken);
}
