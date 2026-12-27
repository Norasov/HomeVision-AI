using HomeVision.Application.DTOs;
using HomeVision.Application.Interfaces;
using HomeVision.Application.Security;
using HomeVision.Infrastructure.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HomeVision.Infrastructure.Identity;

/// <summary>Находит или создаёт пользователя после входа через Google.</summary>
public class ExternalLoginService(
    UserManager<AppUser> userManager, AppDbContext context, IExternalCodeService codes, FrontendSettings frontend,
    ILogger<ExternalLoginService> logger) : IExternalLoginService
{
    private const string Provider = "Google";

    public async Task<string> CompleteAsync(ExternalUserDto? user, CancellationToken cancellationToken)
    {
        if (user is null)
            return Fail("failed");

        // Человек узнаётся по Id Google, а не по почте: её можно сменить
        var known = await userManager.FindByLoginAsync(Provider, user.Key);
        if (known is null && await userManager.FindByEmailAsync(user.Email) is { } local)
        {
            // Б-24. Привязывать нельзя: почту при регистрации никто не проверял, её мог занять другой человек
            logger.LogWarning("Google login refused: email belongs to user {UserId}", local.Id);
            return Fail("email-taken");
        }

        known ??= await CreateUserAsync(user);
        if (known is null)
            return Fail("failed");

        if (await codes.CreateAsync(known.Id, cancellationToken) is not { } code)
            return Fail("unavailable");

        logger.LogInformation("User {UserId} signed in with Google", known.Id);
        return frontend.GetExternalLoginUrl("code", code);
    }

    /// <summary>Пользователь без пароля. Пароль он сможет задать через сброс по почте.</summary>
    private async Task<AppUser?> CreateUserAsync(ExternalUserDto dto)
    {
        var user = new AppUser
        {
            UserName = dto.Email,
            Email = dto.Email,
            EmailConfirmed = true,    // почту проверил Google
            FullName = dto.Name,
            CreatedAt = DateTime.UtcNow
        };

        // CreateAsync сохраняет и эту запись, поэтому пользователь без привязки к Google не останется
        context.UserLogins.Add(new IdentityUserLogin<string>
        {
            LoginProvider = Provider,
            ProviderKey = dto.Key,
            ProviderDisplayName = Provider,
            UserId = user.Id
        });

        IdentityResult result;
        try
        {
            result = await userManager.CreateAsync(user);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            result = IdentityResult.Failed();    // тот же человек одновременно вошёл в другой вкладке
        }

        if (!result.Succeeded)
        {
            logger.LogWarning("User was not created after Google login: {Errors}", result.Errors.Select(e => e.Code));
            return null;
        }

        await userManager.AddToRoleAsync(user, RoleNames.Customer);
        logger.LogInformation("User {UserId} registered with Google", user.Id);
        return user;
    }

    private string Fail(string reason) => frontend.GetExternalLoginUrl("error", reason);
}
