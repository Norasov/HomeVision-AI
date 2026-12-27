using HomeVision.Application.Interfaces;
using HomeVision.Infrastructure.Data;
using HomeVision.Infrastructure.Identity;
using HomeVision.Infrastructure.Repositories;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace HomeVision.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException("Не задана обязательная настройка ConnectionStrings:DefaultConnection.");

        services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));
        services.AddScoped<IRoomTypeRepository, RoomTypeRepository>();
        services.AddScoped<IGenerationRunRepository, GenerationRunRepository>();
        services.AddScoped<IProjectRepository, ProjectRepository>();
        services.AddMemoryCache();
        services.AddUsers(JwtSettings.Read(configuration));
        return services;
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
            .AddErrorDescriber<RussianIdentityErrorDescriber>();

        services.AddSingleton(jwtSettings);
        services.AddScoped<IJwtTokenService, JwtTokenService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IUserAdminService, UserAdminService>();
        services.AddHostedService<StartupSeedService>();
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
