namespace HomeVision.Domain.Planning;

/// <summary>Итог операции: значение или нарушенное правило. Заменяет исключения для ожидаемых ошибок.</summary>
public sealed class Result<T> where T : class
{
    private readonly T? _value;

    private Result(T? value, PlanViolation? violation)
    {
        _value = value;
        Violation = violation;
    }

    public PlanViolation? Violation { get; }

    public bool IsValid => Violation is null;

    /// <summary>Читать только после проверки IsValid: обращение к значению неудачного результата — ошибка в коде.</summary>
    public T Value => _value ?? throw new InvalidOperationException($"{Violation?.Code}: {Violation?.Message}");

    public static Result<T> Ok(T value) => new(value, null);

    public static Result<T> Fail(string code, string message) => new(null, new PlanViolation(code, message));
}
