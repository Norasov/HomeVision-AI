using Asp.Versioning;
using HomeVision.Application.DTOs;
using HomeVision.Application.Interfaces;
using HomeVision.Application.Responses;
using HomeVision.WebApi.Extensions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace HomeVision.WebApi.Controllers.V1;

[ApiVersion("1.0")]
public class AuthController(
    IAuthService authService, IPasswordResetService passwordResetService, IProfileService profileService) : ApiControllerBase
{
    /// <summary>Регистрация. Новый пользователь получает роль Customer.</summary>
    [HttpPost("register")]
    [EnableRateLimiting(WebApiRegistration.LoginPolicy)]
    public async Task<ActionResult<GenericResponse<UserDto>>> Register(RegisterDto dto, CancellationToken cancellationToken) =>
        ToResponse(await authService.RegisterAsync(dto, cancellationToken));

    /// <summary>Вход. После 5 неудачных попыток блокируется на 15 минут.</summary>
    [HttpPost("login")]
    [EnableRateLimiting(WebApiRegistration.LoginPolicy)]
    public async Task<ActionResult<GenericResponse<LoginResponse>>> Login(LoginDto dto, CancellationToken cancellationToken) =>
        ToResponse(await authService.LoginAsync(dto, cancellationToken));

    /// <summary>Письмо со ссылкой для сброса пароля. Ответ одинаковый для известной и неизвестной почты.</summary>
    [HttpPost("forgot-password")]
    [EnableRateLimiting(WebApiRegistration.LoginPolicy)]
    public async Task<ActionResult<GenericResponse<object?>>> ForgotPassword(ForgotPasswordDto dto, CancellationToken cancellationToken) =>
        ToResponse(await passwordResetService.RequestAsync(dto, cancellationToken));

    /// <summary>Новый пароль по ссылке из письма. Ссылка действует 1 час и срабатывает один раз.</summary>
    [HttpPost("reset-password")]
    [EnableRateLimiting(WebApiRegistration.LoginPolicy)]
    public async Task<ActionResult<GenericResponse<object?>>> ResetPassword(ResetPasswordDto dto) =>
        ToResponse(await passwordResetService.ResetAsync(dto));

    /// <summary>Данные вошедшего пользователя и его роли.</summary>
    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<GenericResponse<UserDto>>> GetMe(CancellationToken cancellationToken) =>
        ToResponse(await profileService.GetAsync(UserId!, cancellationToken));

    /// <summary>Меняет имя и профиль автора.</summary>
    [HttpPut("me/profile")]
    [Authorize]
    public async Task<ActionResult<GenericResponse<UserDto>>> UpdateProfile(
        UpdateProfileDto dto, CancellationToken cancellationToken) =>
        ToResponse(await profileService.UpdateAsync(UserId!, dto, cancellationToken));
}
