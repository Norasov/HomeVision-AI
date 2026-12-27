using HomeVision.Application.DTOs;
using HomeVision.Application.Interfaces;
using HomeVision.Infrastructure.Data;
using HomeVision.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace HomeVision.Infrastructure.Tests;

public class ExternalLoginPostgresTests(PostgresDatabase database) : IClassFixture<PostgresDatabase>
{
    // InMemory не проверяет ни внешний ключ, ни уникальность
    [PostgresFact]
    public async Task Complete_SameGoogleUserInTwoTabs_CreatesOneUserWithLogin()
    {
        // Arrange
        await using (var context = database.CreateContext())
        {
            context.Roles.Add(new IdentityRole("Customer") { NormalizedName = "CUSTOMER" });
            await context.SaveChangesAsync();
        }

        var user = new ExternalUserDto(Guid.NewGuid().ToString(), $"{Guid.NewGuid():N}@homevision.test", "Анна");

        // Act
        await Task.WhenAll(LoginAsync(user), LoginAsync(user));
        var url = await LoginAsync(user);

        // Assert
        Assert.StartsWith("https://site.test/external-login?code=", url);
        await using var saved = database.CreateContext();
        var id = (await saved.Users.SingleAsync(u => u.Email == user.Email)).Id;
        Assert.Equal(id, (await saved.UserLogins.SingleAsync(l => l.ProviderKey == user.Key)).UserId);
        Assert.Single(await saved.UserRoles.Where(r => r.UserId == id).ToListAsync());
    }

    private async Task<string> LoginAsync(ExternalUserDto user)
    {
        await using var context = database.CreateContext();
        var services = new ServiceCollection().AddLogging().AddSingleton(context);
        services.AddIdentityCore<AppUser>(o => o.User.RequireUniqueEmail = true).AddRoles<IdentityRole>().AddEntityFrameworkStores<AppDbContext>();
        await using var provider = services.BuildServiceProvider();

        var codes = new Mock<IExternalCodeService>();
        codes.Setup(c => c.CreateAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync("code");
        var service = new ExternalLoginService(
            provider.GetRequiredService<UserManager<AppUser>>(), context, codes.Object,
            new FrontendSettings("https://site.test"), NullLogger<ExternalLoginService>.Instance);
        return await service.CompleteAsync(user, CancellationToken.None);
    }
}
