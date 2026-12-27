using HomeVision.Application.DTOs;
using HomeVision.Application.Interfaces;
using HomeVision.Application.Responses;
using HomeVision.Application.Security;
using HomeVision.Domain.Entities;
using HomeVision.Infrastructure.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HomeVision.Infrastructure.Identity;

/// <summary>Регистрация, вход и данные самого пользователя. В журнал пишется только UserId (Ж-03).</summary>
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

    public async Task<GenericResponse<UserDto>> GetUserAsync(string userId, CancellationToken cancellationToken) =>
        await context.QueryUsers().SingleOrDefaultAsync(u => u.Id == userId, cancellationToken) is { } user
            ? GenericResponse<UserDto>.Ok(user)
            : UserNotFound();

    public async Task<GenericResponse<UserDto>> UpdateProfileAsync(
        string userId, UpdateProfileDto dto, CancellationToken cancellationToken)
    {
        var hasDisplayName = !string.IsNullOrWhiteSpace(dto.DisplayName);
        if (dto.Bio is not null && !hasDisplayName)
            return GenericResponse<UserDto>.Fail(400, "Вместе с полем bio нужно поле displayName.");

        var user = await context.Users.SingleOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null)
            return UserNotFound();

        user.FullName = dto.FullName!.Trim();
        if (hasDisplayName)
        {
            var profile = await context.AuthorProfiles.SingleOrDefaultAsync(p => p.UserId == userId, cancellationToken);
            if (profile is null)
            {
                profile = new AuthorProfile { UserId = userId };
                context.AuthorProfiles.Add(profile);
            }

            profile.DisplayName = dto.DisplayName!.Trim();
            profile.Bio = dto.Bio?.Trim() ?? "";
        }

        await context.SaveChangesAsync(cancellationToken);
        return await GetUserAsync(userId, cancellationToken);
    }

    private static GenericResponse<LoginResponse> WrongLogin() =>
        GenericResponse<LoginResponse>.Fail(401, "Неверная почта или пароль");

    private static GenericResponse<UserDto> UserNotFound() => GenericResponse<UserDto>.Fail(404, "Пользователь не найден.");
}
