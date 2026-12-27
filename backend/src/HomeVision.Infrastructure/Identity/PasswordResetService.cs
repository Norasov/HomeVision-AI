using System.Text;
using HomeVision.Application.DTOs;
using HomeVision.Application.Interfaces;
using HomeVision.Application.Responses;
using HomeVision.Domain.Entities;
using HomeVision.Infrastructure.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Logging;

namespace HomeVision.Infrastructure.Identity;

/// <summary>Сброс пароля по ссылке из письма (Б-19 — Б-21).</summary>
public class PasswordResetService(
    UserManager<AppUser> userManager, AppDbContext context, FrontendSettings frontend,
    ILogger<PasswordResetService> logger) : IPasswordResetService
{
    public async Task<GenericResponse<object?>> RequestAsync(ForgotPasswordDto dto, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByEmailAsync(dto.Email!.Trim());
        if (user is null)
        {
            logger.LogInformation("Password reset requested for unknown email");
        }
        else
        {
            // В токене Identity есть символы «+» и «/», поэтому в ссылке он закодирован
            var token = await userManager.GeneratePasswordResetTokenAsync(user);
            var code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
            context.EmailMessages.Add(new EmailMessage
            {
                To = user.Email!,
                Subject = "Сброс пароля HomeVision AI",
                Body = $"""
                    Здравствуйте!

                    Чтобы задать новый пароль, откройте ссылку. Она действует 1 час и сработает один раз:
                    {frontend.BaseUrl}/reset-password?userId={user.Id}&token={code}

                    Если вы не просили сбросить пароль, ничего не делайте.
                    """,
                NextAttemptAt = DateTime.UtcNow
            });
            await context.SaveChangesAsync(cancellationToken);
            logger.LogInformation("Password reset requested for user {UserId}", user.Id);
        }

        return GenericResponse<object?>.Ok(null, "Если адрес зарегистрирован, мы отправили письмо");
    }

    public async Task<GenericResponse<object?>> ResetAsync(ResetPasswordDto dto)
    {
        // Неизвестный пользователь и неверный токен отвечают одинаково
        if (await userManager.FindByIdAsync(dto.UserId!) is not { } user || Decode(dto.Token!) is not { } token)
            return Fail(userManager.ErrorDescriber.InvalidToken());

        var result = await userManager.ResetPasswordAsync(user, token, dto.NewPassword!);
        if (!result.Succeeded)
            return Fail([.. result.Errors]);

        // Человек доказал, что почта его, поэтому блокировка за неверные пароли больше не нужна
        await userManager.SetLockoutEndDateAsync(user, null);
        await userManager.ResetAccessFailedCountAsync(user);
        logger.LogInformation("Password of user {UserId} changed by email link", user.Id);
        return GenericResponse<object?>.Ok(null, "Пароль изменён");
    }

    private static string? Decode(string code)
    {
        try
        {
            return Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(code));
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private static GenericResponse<object?> Fail(params IdentityError[] errors) =>
        GenericResponse<object?>.Fail(400, [.. errors.Select(e => e.Description)]);
}
