namespace HomeVision.Application.Responses;

/// <summary>Единый формат всех ответов API с телом, включая ошибки (раздел 5.1 ТЗ).</summary>
public class GenericResponse<T>
{
    public bool Success { get; init; }
    public int Code { get; init; }
    public string Message { get; init; } = "";
    public T? Data { get; init; }
    public List<string> Errors { get; init; } = [];

    public static GenericResponse<T> Ok(T data, string message = "Success", int code = 200) =>
        new() { Success = true, Code = code, Data = data, Message = message };

    public static GenericResponse<T> Fail(int code, params string[] errors) =>
        new() { Success = false, Code = code, Message = "Operation failed", Errors = [.. errors] };
}
