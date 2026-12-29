using HomeVision.Application.Interfaces;
using HomeVision.Infrastructure.Ai;
using HomeVision.Infrastructure.Caching;
using HomeVision.Infrastructure.Data;
using HomeVision.Infrastructure.Email;
using HomeVision.Infrastructure.Identity;
using HomeVision.Infrastructure.Jobs;
using HomeVision.Infrastructure.Repositories;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Quartz;
using StackExchange.Redis;

namespace HomeVision.Infrastructure;

public static class DependencyInjection
{
    private const int RedisTimeoutMs = 1_000;

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException("Не задана обязательная настройка ConnectionStrings:DefaultConnection.");

        services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));
        services.AddScoped<IRoomTypeRepository, RoomTypeRepository>();
        services.AddScoped<IGenerationRunRepository, GenerationRunRepository>();
        services.AddScoped<IProjectRepository, ProjectRepository>();
        services.AddScoped<IListingRepository, ListingRepository>();
        services.AddScoped<IAccessRequestRepository, AccessRequestRepository>();
        services.AddListingCache(configuration.GetConnectionString("Redis"));
        services.AddMemoryCache();
        services.AddUsers(JwtSettings.Read(configuration));
        services.AddAssistant(configuration);
        services.AddEmail(configuration);
        services.AddNightJobs();
        return services;
    }

    private static void AddListingCache(this IServiceCollection services, string? redis)
    {
        services.AddScoped<IListingCache, ListingCache>();
        if (string.IsNullOrWhiteSpace(redis))
        {
            services.AddDistributedMemoryCache();    // один экземпляр API без Redis, например при разработке
            return;
        }

        var options = ConfigurationOptions.Parse(redis);
        options.AbortOnConnectFail = false;    // приложение запускается и без Redis, а потом подключается само
        options.BacklogPolicy = BacklogPolicy.FailFast;    // без связи отвечаем из базы сразу, а не ждём
        options.ConnectTimeout = RedisTimeoutMs;
        options.SyncTimeout = RedisTimeoutMs;
        services.AddStackExchangeRedisCache(o => o.ConfigurationOptions = options);
    }

    private static void AddUsers(this IServiceCollection services, JwtSettings jwtSettings)
    {
        // Именно AddIdentityCore: AddIdentity включает cookie, и вместо 401 приходит переадресация (Б-09)
        services.AddIdentityCore<AppUser>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.User.AllowedUserNameCharacters = "";    // имя — это почта, её проверяет RegisterDto

                options.Password.RequiredLength = 8;
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;

                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            })
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<AppDbContext>()
            .AddSignInManager()
            .AddPasswordValidator<LetterPasswordValidator>()
            .AddErrorDescriber<RussianIdentityErrorDescriber>()
            .AddDefaultTokenProviders();
        services.Configure<DataProtectionTokenProviderOptions>(options => options.TokenLifespan = TimeSpan.FromHours(1));    // Б-20

        // Этими ключами защищены ссылки из писем. В базе они переживают пересоздание контейнера (Б-22)
        services.AddDataProtection().SetApplicationName("HomeVision").PersistKeysToDbContext<AppDbContext>();

        services.AddSingleton(jwtSettings);
        services.AddScoped<IJwtTokenService, JwtTokenService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IUserAdminService, UserAdminService>();
        services.AddScoped<IPasswordResetService, PasswordResetService>();
        services.AddScoped<IProfileService, ProfileService>();
        services.AddScoped<IExternalLoginService, ExternalLoginService>();
        services.AddScoped<IExternalCodeService, ExternalCodeService>();
        services.AddHostedService<StartupSeedService>();
    }

    private static void AddAssistant(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton(new GeminiSettings(configuration["Gemini:ApiKey"] ?? "", configuration["Gemini:Model"] ?? ""));
        services.AddHttpClient<IAiService, GeminiService>(client => client.Timeout = TimeSpan.FromSeconds(15));    // ИИ-08
    }

    private static void AddEmail(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton(SmtpSettings.Read(configuration));
        services.AddSingleton(FrontendSettings.Read(configuration));
        services.AddScoped<IEmailSender, MailKitEmailSender>();
        services.AddScoped<EmailQueue>();
        services.AddHostedService<EmailSenderWorker>();
    }

    /// <summary>Ночные задачи Quartz. Расписание — в UTC (Ф-05).</summary>
    private static void AddNightJobs(this IServiceCollection services)
    {
        services.AddScoped<IUsageReportService, UsageReportService>();
        services.AddQuartz(quartz =>
        {
            AddJob<CleanupDraftsJob>("0 30 1 * * ?");    // до очистки запусков: запуск удалённого черновика уйдёт в ту же ночь
            AddJob<CleanupRunsJob>("0 0 2 * * ?");
            AddJob<UsageReportJob>("0 30 2 * * ?");

            void AddJob<T>(string cron) where T : IJob => quartz.ScheduleJob<T>(trigger => trigger
                .WithIdentity(typeof(T).Name)
                .WithCronSchedule(cron, schedule => schedule.InTimeZone(TimeZoneInfo.Utc)));
        });
        services.AddQuartzHostedService(options => options.WaitForJobsToComplete = true);
    }

    /// <summary>Применяет миграции при запуске (БД-08). Без базы приложение не стартует.</summary>
    public static async Task MigrateDatabaseAsync(this IServiceProvider services)
    {
        // DbContext — scoped-сервис, вне запроса ему нужен свой scope
        await using var scope = services.CreateAsyncScope();
        try
        {
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
        }
        catch (Exception ex)
        {
            scope.ServiceProvider.GetRequiredService<ILogger<AppDbContext>>()
                .LogCritical(ex, "Database migration failed, the application cannot start");
            throw;
        }
    }
}
