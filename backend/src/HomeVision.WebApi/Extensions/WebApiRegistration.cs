using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Asp.Versioning;
using HomeVision.Application.Responses;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace HomeVision.WebApi.Extensions;

/// <summary>Регистрация слоя WebApi.</summary>
public static class WebApiRegistration
{
    public const string FrontendPolicy = "Frontend";
    public const string PublicReadPolicy = "PublicRead";
    public const string GenerationPolicy = "Generation";

    public static IServiceCollection AddWebApi(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddApiControllers();
        services.AddCorsPolicies(configuration);
        services.AddRequestLimits(configuration);
        services.AddTrustedProxies(configuration);

        services.AddApiVersioning(options =>
            {
                options.DefaultApiVersion = new ApiVersion(1, 0);
                options.ReportApiVersions = true;
                options.ApiVersionReader = new UrlSegmentApiVersionReader();    // версия только в адресе (API-26)
            })
            .AddMvc()
            .AddApiExplorer(options =>
            {
                options.GroupNameFormat = "'v'V";              // имя документа Swagger: v1
                options.SubstituteApiVersionInUrl = true;
            });

        services.AddSwaggerGen();
        services.ConfigureOptions<ConfigureSwaggerOptions>();
        return services;
    }

    private static void AddApiControllers(this IServiceCollection services)
    {
        services.AddRouting(options => options.LowercaseUrls = true);

        services.AddControllers(options =>
            {
                options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
                options.ModelBindingMessageProvider.SetMissingRequestBodyRequiredValueAccessor(
                    () => "Тело запроса пустое.");
            })
            .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(
                new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false)))
            .ConfigureApiBehaviorOptions(options =>
            {
                // Без этого [ApiController] отвечает в своём формате ProblemDetails (API-03)
                options.SuppressMapClientErrors = true;
                options.InvalidModelStateResponseFactory = context =>
                    new BadRequestObjectResult(GenericResponse<object>.Fail(400, GetErrors(context.ModelState)));
            });
    }

    private static string[] GetErrors(ModelStateDictionary modelState) =>
    [
        // Ключ с «$» — путь в JSON, который не удалось прочитать. Текст исключения наружу не отдаём
        .. modelState.SelectMany(field => field.Value!.Errors.Select(error =>
            field.Key.StartsWith('$') ? $"Не удалось прочитать JSON, место ошибки: {field.Key}" : error.ErrorMessage))
    ];

    private static void AddCorsPolicies(this IServiceCollection services, IConfiguration configuration)
    {
        var origins = configuration.GetSection("Cors:Origins").Get<string[]>();
        if (origins is null or [])
            throw new InvalidOperationException("Не задана обязательная настройка Cors:Origins.");

        services.AddCors(options =>
        {
            options.AddPolicy(FrontendPolicy, policy => policy
                .WithOrigins(origins)
                .AllowAnyMethod()
                .AllowAnyHeader()
                .SetPreflightMaxAge(TimeSpan.FromMinutes(10)));

            options.AddPolicy(PublicReadPolicy, policy => policy
                .AllowAnyOrigin()
                .AllowAnyHeader()
                .WithMethods("GET"));
        });
    }

    private static void AddRequestLimits(this IServiceCollection services, IConfiguration configuration)
    {
        var generationPerMinute = configuration.GetValue("RateLimits:GenerationPerMinute", 10);

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = async (context, cancellationToken) =>
                await context.HttpContext.Response.WriteAsJsonAsync(
                    GenericResponse<object>.Fail(429, "Слишком много запросов, повторите через минуту."),
                    cancellationToken);

            options.AddPolicy(GenerationPolicy, context => RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = generationPerMinute,
                    Window = TimeSpan.FromMinutes(1)
                }));
        });
    }

    private static void AddTrustedProxies(this IServiceCollection services, IConfiguration configuration)
    {
        var proxies = configuration.GetSection("ForwardedHeaders:KnownProxies").Get<string[]>() ?? [];

        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.KnownIPNetworks.Clear();
            options.KnownProxies.Clear();
            foreach (var proxy in proxies)
                options.KnownProxies.Add(IPAddress.Parse(proxy));

            // С пустым списком ASP.NET Core доверяет всем, поэтому без прокси заголовки не читаем (API-21)
            options.ForwardedHeaders = proxies.Length == 0
                ? ForwardedHeaders.None
                : ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        });
    }
}
