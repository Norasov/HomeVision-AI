using System.Diagnostics;

namespace HomeVision.WebApi.Middleware;

/// <summary>Стоит снаружи обработки ошибок, поэтому видит итоговый статус (API-19).</summary>
public class RequestLoggingMiddleware(RequestDelegate next, ILogger<RequestLoggingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var startedAt = Stopwatch.GetTimestamp();

        await next(context);

        var status = context.Response.StatusCode;
        // Отказы в доступе, конфликты и превышение лимита — предупреждения (раздел 10 ТЗ)
        var level = status is 401 or 403 or 409 or 429 ? LogLevel.Warning : LogLevel.Information;
        logger.Log(level, "{Method} {Path} finished: {StatusCode} in {DurationMs} ms",
            context.Request.Method, context.Request.Path, status,
            (long)Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds);
    }
}
