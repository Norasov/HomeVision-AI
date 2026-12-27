namespace HomeVision.Domain.Planning;

/// <summary>Нарушение правила из ТЗ. Code — номер правила, например «Г-07».</summary>
public sealed record PlanViolation(string Code, string Message);
