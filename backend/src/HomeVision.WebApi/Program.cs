using HomeVision.Application;
using HomeVision.Application.Responses;
using HomeVision.Domain.Planning;
using HomeVision.Infrastructure;
using HomeVision.WebApi.Extensions;
using HomeVision.WebApi.Middleware;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApplication(
    builder.Configuration.GetSection("Generator").Get<GenerationSettings>() ?? new GenerationSettings(),
    builder.Configuration["AUTOMAPPER_LICENSE_KEY"]);
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddWebApi(builder.Configuration);

var app = builder.Build();

if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
    await app.Services.MigrateDatabaseAsync();

// Порядок обязателен, раздел 5.5 ТЗ
app.UseForwardedHeaders();                        // настоящий адрес и https за Nginx
app.UseMiddleware<RequestLoggingMiddleware>();
app.UseMiddleware<ExceptionHandlingMiddleware>();

// Ответы 404, 405 и 415 самого ASP.NET Core приходят без тела, приводим их к единому формату
app.UseStatusCodePages(async context =>
{
    var response = context.HttpContext.Response;
    var error = response.StatusCode switch
    {
        404 => "Адрес не найден.",
        405 => "Метод не поддерживается.",
        415 => "Ожидается тело в формате JSON.",
        _ => "Запрос не выполнен."
    };
    await response.WriteAsJsonAsync(GenericResponse<object>.Fail(response.StatusCode, error));
});

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        foreach (var version in app.DescribeApiVersions())
            options.SwaggerEndpoint($"/swagger/{version.GroupName}/swagger.json", version.GroupName);
    });
}

app.UseHttpsRedirection();
app.UseRouting();
app.UseCors(WebApiRegistration.FrontendPolicy);
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();
