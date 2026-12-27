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
public class AuthController(IAuthService authService) : ApiControllerBase
{
    /// <summary>Регистрация. Новый пользователь получает роль Customer.</summary>
    [HttpPost("register")]
    public async Task<ActionResult<GenericResponse<UserDto>>> Register(RegisterDto dto, CancellationToken cancellationToken) =>
        ToResponse(await authService.RegisterAsync(dto, cancellationToken));

    /// <summary>Вход. После 5 неудачных попыток блокируется на 15 минут.</summary>
    [HttpPost("login")]
    [EnableRateLimiting(WebApiRegistration.LoginPolicy)]
    public async Task<ActionResult<GenericResponse<LoginResponse>>> Login(LoginDto dto, CancellationToken cancellationToken) =>
        ToResponse(await authService.LoginAsync(dto, cancellationToken));

    /// <summary>Данные вошедшего пользователя и его роли.</summary>
    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<GenericResponse<UserDto>>> GetMe(CancellationToken cancellationToken) =>
        ToResponse(await authService.GetUserAsync(UserId!, cancellationToken));

    /// <summary>Меняет имя и профиль автора.</summary>
    [HttpPut("me/profile")]
    [Authorize]
    public async Task<ActionResult<GenericResponse<UserDto>>> UpdateProfile(
        UpdateProfileDto dto, CancellationToken cancellationToken) =>
        ToResponse(await authService.UpdateProfileAsync(UserId!, dto, cancellationToken));
}
