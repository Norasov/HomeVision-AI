namespace HomeVision.Domain.Planning;

/// <summary>Сколько кандидатов отклонено по одной причине (ПВ-05). Code — номер проверки или «layout», если план не построился.</summary>
public sealed record Rejection(string Code, int Count);
