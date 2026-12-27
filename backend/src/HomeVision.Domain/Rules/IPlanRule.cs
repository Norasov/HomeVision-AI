using HomeVision.Domain.Planning;

namespace HomeVision.Domain.Rules;

/// <summary>Одна обязательная проверка плана (раздел 7.5 ТЗ). Пустой список означает, что проверка пройдена.</summary>
public interface IPlanRule
{
    string Code { get; }

    IReadOnlyList<PlanViolation> Check(Plan plan, Brief brief);
}
