using HomeVision.Domain.Entities;
using HomeVision.Domain.Planning;
using HomeVision.Domain.Rules;

namespace HomeVision.Application.Generation;

public sealed record GenerationResult(
    GenerationRunStatus Status,
    IReadOnlyList<Plan> Variants,
    IReadOnlyList<Conflict> Conflicts,
    IReadOnlyList<Rejection> Rejections,
    int Attempts,
    bool IsInterrupted);

public interface IPlanGenerator
{
    GenerationSettings Settings { get; }

    GenerationResult Generate(Brief brief, long seed, CancellationToken cancellationToken);
}

/// <summary>
/// Строит кандидатов, проверяет их правилами и отбирает лучшие. Перебирает все попытки до конца,
/// поэтому ответ не зависит от скорости компьютера (ПВ-01).
/// </summary>
public sealed class PlanGenerator(
    IEnumerable<ILayoutStrategy> strategies, IEnumerable<IPlanRule> rules, GenerationSettings settings) : IPlanGenerator
{
    /// <summary>Увеличить при любом изменении, от которого тот же seed даёт другой план (ПВ-05).</summary>
    public const string Version = "7";

    private const string LayoutFailed = "layout";

    public GenerationSettings Settings => settings;

    public GenerationResult Generate(Brief brief, long seed, CancellationToken cancellationToken)
    {
        var conflicts = ConflictFinder.Find(brief);
        if (conflicts.Count > 0)
            return new GenerationResult(GenerationRunStatus.Conflict, [], conflicts, [], 0, false);

        var strategy = strategies.FirstOrDefault(s => s.CanHandle(brief));
        if (strategy is null)
            return new GenerationResult(GenerationRunStatus.NotFound, [], [], [], 0, false);

        using var timeLimit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeLimit.CancelAfter(settings.TimeLimitMs);

        var attempts = 0;
        List<(Plan? Plan, string? RejectedBy)> candidates;
        try
        {
            candidates = ParallelEnumerable.Range(0, settings.MaxAttempts)
                .AsOrdered()
                .WithDegreeOfParallelism(settings.Parallelism)
                .WithCancellation(timeLimit.Token)
                .Select(i =>
                {
                    Interlocked.Increment(ref attempts);
                    return TryCandidate(strategy, brief, SplitMix64.GetCandidateSeed(seed, i));
                })
                .ToList();
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new GenerationResult(GenerationRunStatus.NotFound, [], [], [], attempts, IsInterrupted: true);
        }

        var variants = VariantSelector.Select(candidates.Select(c => c.Plan).OfType<Plan>(), settings);
        var rejections = candidates
            .Where(c => c.RejectedBy is not null)
            .GroupBy(c => c.RejectedBy!)
            .Select(g => new Rejection(g.Key, g.Count()))
            .OrderBy(r => r.Code, StringComparer.Ordinal)
            .ToList();

        return new GenerationResult(
            variants.Count > 0 ? GenerationRunStatus.Success : GenerationRunStatus.NotFound,
            variants, [], rejections, attempts, false);
    }

    private (Plan? Plan, string? RejectedBy) TryCandidate(ILayoutStrategy strategy, Brief brief, long candidateSeed)
    {
        var plan = strategy.TryBuild(brief, candidateSeed, settings);
        if (plan is null)
            return (null, LayoutFailed);

        var failed = rules.FirstOrDefault(r => r.Check(plan, brief).Count > 0);
        return failed is null ? (plan, null) : (null, failed.Code);
    }
}
