using HomeVision.Domain.Entities;

namespace HomeVision.Application.Interfaces;

public interface IGenerationRunRepository
{
    Task AddAsync(GenerationRun run, CancellationToken cancellationToken);

    Task<GenerationRun?> FindAsync(Guid id, CancellationToken cancellationToken);
}
