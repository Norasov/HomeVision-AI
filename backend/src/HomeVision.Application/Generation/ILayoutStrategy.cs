using HomeVision.Domain.Planning;

namespace HomeVision.Application.Generation;

/// <summary>Способ расставить комнаты. Одинаковые аргументы всегда дают одинаковый план (ПВ-01).</summary>
public interface ILayoutStrategy
{
    bool CanHandle(Brief brief);

    /// <summary>Возвращает null, если с этим candidateSeed план не построился.</summary>
    Plan? TryBuild(Brief brief, long candidateSeed, GenerationSettings settings);
}
