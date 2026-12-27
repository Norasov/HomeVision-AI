using HomeVision.Application.Interfaces;
using HomeVision.Infrastructure.Data;
using HomeVision.Infrastructure.Repositories;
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
        return services;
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
