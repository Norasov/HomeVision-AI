using System.Security.Claims;
using HomeVision.Application.DTOs;
using HomeVision.Application.Interfaces;
using HomeVision.Application.Responses;
using HomeVision.Application.Security;
using HomeVision.Infrastructure.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HomeVision.Infrastructure.Identity;

/// <summary>Действия администратора. Новые права действуют после следующего входа пользователя (Б-10).</summary>
public class UserAdminService(
    UserManager<AppUser> userManager, AppDbContext context, ILogger<UserAdminService> logger) : IUserAdminService
{
    public async Task<GenericResponse<List<UserDto>>> GetUsersAsync(PageQuery page, CancellationToken cancellationToken) =>
        await context.QueryUsers()
            .OrderBy(u => u.CreatedAt)
            .ThenBy(u => u.Id)
            .ToPagedResponseAsync(page, cancellationToken);

    public async Task<GenericResponse<UserDto>> SetRolesAsync(string userId, SetRolesDto dto, CancellationToken cancellationToken)
    {
        if (dto.Roles!.Except(RoleNames.All).Any())
            return GenericResponse<UserDto>.Fail(400, $"Поле roles: допустимы {string.Join(", ", RoleNames.All)}.");

        var user = await userManager.FindByIdAsync(userId);
        if (user is null)
            return UserNotFound();

        var current = await userManager.GetRolesAsync(user);
        var added = dto.Roles!.Except(current).ToList();
        var removed = current.Except(dto.Roles!).ToList();

        // Б-14. Последним может быть только сам вызывающий, поэтому сравнивать Id не нужно
        if (removed.Contains(RoleNames.Admin) && (await userManager.GetUsersInRoleAsync(RoleNames.Admin)).Count == 1)
            return GenericResponse<UserDto>.Fail(400, "Нельзя снять роль Admin с единственного администратора.");

        var result = await userManager.AddToRolesAsync(user, added);
        if (result.Succeeded)
            result = await userManager.RemoveFromRolesAsync(user, removed);
        if (!result.Succeeded)
            return Outdated();

        logger.LogInformation("Roles of user {UserId} changed: added {Added}, removed {Removed}", userId, added, removed);
        return await GetUserAsync(userId, cancellationToken);
    }

    public async Task<GenericResponse<UserDto>> SetVerificationAsync(
        string userId, SetVerificationDto dto, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(userId);
        if (user is null)
            return UserNotFound();

        // Сначала снимаем, чтобы повторное подтверждение не добавило второй claim
        var claim = new Claim(ClaimNames.IsVerified, "true");
        var result = await userManager.RemoveClaimAsync(user, claim);
        if (result.Succeeded && dto.IsVerified == true)
            result = await userManager.AddClaimAsync(user, claim);
        if (!result.Succeeded)
            return Outdated();

        logger.LogInformation("Verification of user {UserId} set to {IsVerified}", userId, dto.IsVerified);
        return await GetUserAsync(userId, cancellationToken);
    }

    private async Task<GenericResponse<UserDto>> GetUserAsync(string userId, CancellationToken cancellationToken) =>
        GenericResponse<UserDto>.Ok(await context.QueryUsers().SingleAsync(u => u.Id == userId, cancellationToken));

    private static GenericResponse<UserDto> UserNotFound() => GenericResponse<UserDto>.Fail(404, "Пользователь не найден.");

    /// <summary>Identity сравнивает метку версии и отказывает, если пользователя уже изменил другой запрос.</summary>
    private static GenericResponse<UserDto> Outdated() =>
        GenericResponse<UserDto>.Fail(409, "Пользователь уже изменён. Повторите действие.");
}
