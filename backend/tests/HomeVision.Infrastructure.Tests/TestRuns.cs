using HomeVision.Domain.Entities;
using HomeVision.Domain.Planning;

namespace HomeVision.Infrastructure.Tests;

internal static class TestRuns
{
    public static GenerationRun Create(GenerationRunStatus status, long durationMs, DateTime createdAt) => new()
    {
        Brief = new Brief(PlanMode.Apartment, 10_000, 6_500, IsAssumed: true, Side.South, [Side.North], []),
        Settings = new GenerationSettings(),
        Status = status,
        DurationMs = durationMs,
        CreatedAt = createdAt
    };
}
