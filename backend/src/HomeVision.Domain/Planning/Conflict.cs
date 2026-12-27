namespace HomeVision.Domain.Planning;

/// <summary>Доказанное противоречие в анкете: сколько нужно, сколько есть и какие поля можно изменить.</summary>
public sealed record Conflict(
    string Code,
    string Message,
    IReadOnlyList<string> CanChange,
    int? RequiredMm = null,
    int? AvailableMm = null,
    long? RequiredMm2 = null,
    long? AvailableMm2 = null);
