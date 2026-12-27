using HomeVision.Application.DTOs;
using HomeVision.Application.Interfaces;
using HomeVision.Application.Responses;
using HomeVision.Application.Security;
using HomeVision.Infrastructure.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HomeVision.Infrastructure.Identity;

/// <summary>Регистрация и вход. В журнал пишется только UserId (Ж-03).</summary>
public class AuthService(
    UserManager<AppUser> userManager, SignInManager<AppUser> signInManager, IJwtTokenService tokens,
    AppDbContext context, ILogger<AuthService> logger) : IAuthService
{
    public async Task<GenericResponse<UserDto>> RegisterAsync(RegisterDto dto, CancellationToken cancellationToken)
    {
        var user = new AppUser
        {
            UserName = dto.Email!.Trim(),
            Email = dto.Email!.Trim(),
            FullName = dto.FullName!.Trim(),
            CreatedAt = DateTime.UtcNow
        };

        IdentityResult result;
        try
        {
            result = await userManager.CreateAsync(user, dto.Password!);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            // Две одновременные регистрации с одной почтой: вторую остановил уникальный индекс
            result = IdentityResult.Failed(userManager.ErrorDescriber.DuplicateEmail(user.Email));
        }

        if (!result.Succeeded)
            return GenericResponse<UserDto>.Fail(400, [.. result.Errors.Select(e => e.Description).Distinct()]);

        await userManager.AddToRoleAsync(user, RoleNames.Customer);
        logger.LogInformation("User {UserId} registered", user.Id);
        return GenericResponse<UserDto>.Ok(
            await context.QueryUsers().SingleAsync(u => u.Id == user.Id, cancellationToken), code: 201);
    }

    public async Task<GenericResponse<LoginResponse>> LoginAsync(LoginDto dto, CancellationToken cancellationToken)
    {
        // Ответ одинаковый для неизвестной почты, неверного пароля и блокировки (Б-05), причина видна только в журнале
        var user = await userManager.FindByEmailAsync(dto.Email!.Trim());
        if (user is null)
        {
            logger.LogWarning("Login failed: unknown email");
            return WrongLogin();
        }

        var result = await signInManager.CheckPasswordSignInAsync(user, dto.Password!, lockoutOnFailure: true);
        if (!result.Succeeded)
        {
            logger.LogWarning("Login failed for user {UserId}: {Reason}",
                user.Id, result.IsLockedOut ? "locked out" : "wrong password");
            return WrongLogin();
        }

        var userDto = await context.QueryUsers().SingleAsync(u => u.Id == user.Id, cancellationToken);
        var (token, expiresAt) = tokens.Create(userDto);
        return GenericResponse<LoginResponse>.Ok(new LoginResponse { Token = token, ExpiresAt = expiresAt, User = userDto });
    }

    private static GenericResponse<LoginResponse> WrongLogin() =>
        GenericResponse<LoginResponse>.Fail(401, "Неверная почта или пароль");
}
