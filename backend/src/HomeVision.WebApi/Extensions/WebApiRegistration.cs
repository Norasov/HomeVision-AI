using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Asp.Versioning;
using HomeVision.Application.Responses;
using HomeVision.Application.Security;
using HomeVision.Infrastructure.Identity;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;

namespace HomeVision.WebApi.Extensions;

/// <summary>Регистрация слоя WebApi.</summary>
public static class WebApiRegistration
{
    public const string FrontendPolicy = "Frontend";
    public const string PublicReadPolicy = "PublicRead";
    public const string GenerationPolicy = "Generation";
    public const string LoginPolicy = "Login";
    public const string AssistantPolicy = "Assistant";
    public const string SavePolicy = "Save";
    public const string VerifiedAuthorPolicy = "VerifiedAuthor";

    public static IServiceCollection AddWebApi(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddApiControllers();
        services.AddCorsPolicies(configuration);
        services.AddRequestLimits(configuration);
        services.AddTrustedProxies(configuration);
        services.AddJwtAuthentication(configuration);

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

        services.AddSwaggerGen(options =>
        {
            // Кнопка Authorize: в неё вставляют токен из ответа /auth/login
            options.AddSecurityDefinition("bearer", new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT"
            });
            options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference("bearer", document)] = []
            });
        });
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
                options.ModelBindingMessageProvider.SetAttemptedValueIsInvalidAccessor(
                    (_, field) => $"Поле {field}: неверное значение.");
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
        if (origins is null or [] || origins.Any(string.IsNullOrWhiteSpace))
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

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = async (context, cancellationToken) =>
                await context.HttpContext.Response.WriteAsJsonAsync(
                    GenericResponse<object>.Fail(429, "Слишком много запросов, повторите через минуту."),
                    cancellationToken);

            AddPerMinute(GenerationPolicy, "RateLimits:GenerationPerMinute", 10);
            AddPerMinute(LoginPolicy, "RateLimits:LoginPerMinute", 5);
            AddPerMinute(AssistantPolicy, "RateLimits:AssistantPerMinute", 10);
            AddPerMinute(SavePolicy, "RateLimits:SavePerMinute", 20);

            void AddPerMinute(string policy, string setting, int defaultLimit)
            {
                var limit = configuration.GetValue(setting, defaultLimit);
                options.AddPolicy(policy, context => RateLimitPartition.GetFixedWindowLimiter(
                    context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions { PermitLimit = limit, Window = TimeSpan.FromMinutes(1) }));
            }
        });
    }

    private static void AddJwtAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer().AddGoogleLogin(configuration);
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<JwtSettings>((options, settings) =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    // Издатель, получатель, срок и подпись проверяются по умолчанию (Б-08)
                    ValidIssuer = settings.Issuer,
                    ValidAudience = settings.Audience,
                    IssuerSigningKey = settings.Key,
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    ClockSkew = TimeSpan.Zero
                };
                options.Events = new JwtBearerEvents
                {
                    // Стандартные ответы 401 и 403 приходят без тела (API-04)
                    OnChallenge = context =>
                    {
                        context.HandleResponse();
                        context.Response.Headers.WWWAuthenticate = JwtBearerDefaults.AuthenticationScheme;
                        return WriteFailAsync(context.Response, 401, "Войдите в систему.");
                    },
                    OnForbidden = context => WriteFailAsync(context.Response, 403, "Недостаточно прав.")
                };
            });
        services.AddAuthorizationBuilder()
            .AddPolicy(VerifiedAuthorPolicy, policy => policy.RequireClaim(ClaimNames.IsVerified, "true"));    // Б-12

        static Task WriteFailAsync(HttpResponse response, int code, string error)
        {
            response.StatusCode = code;
            return response.WriteAsJsonAsync(GenericResponse<object>.Fail(code, error));
        }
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
