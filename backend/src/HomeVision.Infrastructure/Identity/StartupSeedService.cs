using HomeVision.Application.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace HomeVision.Infrastructure.Identity;

/// <summary>Один раз при запуске создаёт роли и первого администратора из настроек (БД-09, раздел 9.2 ТЗ).</summary>
public class StartupSeedService(
    IServiceScopeFactory scopeFactory, IConfiguration configuration, ILogger<StartupSeedService> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        // RoleManager и UserManager — scoped, а служба одна на всё приложение
        await using var scope = scopeFactory.CreateAsyncScope();

        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var name in RoleNames.All)
        {
            if (!await roles.RoleExistsAsync(name))
                ThrowIfFailed(await roles.CreateAsync(new IdentityRole(name)), $"роль {name}");
        }

        await CreateFirstAdminAsync(scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>());
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private async Task CreateFirstAdminAsync(UserManager<AppUser> users)
    {
        if ((await users.GetUsersInRoleAsync(RoleNames.Admin)).Count > 0)
            return;

        var email = configuration["Admin:Email"];
        if (string.IsNullOrWhiteSpace(email))
        {
            logger.LogWarning("Admin:Email is not set, the application has no administrator");
            return;
        }

        // Чужая учётная запись с этой почтой не должна сама стать администратором
        if (await users.FindByEmailAsync(email) is not null)
        {
            logger.LogWarning("Admin:Email belongs to an existing user, the administrator is not created");
            return;
        }

        var password = configuration["Admin:Password"];
        if (string.IsNullOrWhiteSpace(password))
            throw new InvalidOperationException("Не задана обязательная настройка Admin:Password.");

        var admin = new AppUser { UserName = email, Email = email, FullName = "Администратор", CreatedAt = DateTime.UtcNow };
        ThrowIfFailed(await users.CreateAsync(admin, password), "администратора по настройкам Admin:Email и Admin:Password");
        ThrowIfFailed(await users.AddToRoleAsync(admin, RoleNames.Admin), "роль администратора");
        logger.LogInformation("Administrator {UserId} created", admin.Id);
    }

    private static void ThrowIfFailed(IdentityResult result, string what)
    {
        if (!result.Succeeded)
            throw new InvalidOperationException(
                $"Не удалось создать {what}: {string.Join(" ", result.Errors.Select(e => e.Description))}");
    }
}
