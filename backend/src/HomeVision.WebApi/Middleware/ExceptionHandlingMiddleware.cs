using HomeVision.Application.Responses;

namespace HomeVision.WebApi.Middleware;

/// <summary>Записывает непредвиденное исключение в журнал и отвечает 500 без его текста (API-20).</summary>
public class ExceptionHandlingMiddleware(
    RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            // Клиент закрыл соединение: это не ошибка сервера
        }
        catch (Exception ex) when (!context.Response.HasStarted)
        {
            logger.LogError(ex, "Unhandled error on {Method} {Path}",
                context.Request.Method, context.Request.Path);

            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            await context.Response.WriteAsJsonAsync(
                GenericResponse<object>.Fail(500, "Внутренняя ошибка сервера"));
        }
    }
}
