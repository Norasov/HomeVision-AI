using System.Security.Claims;
using Asp.Versioning;
using HomeVision.Application.DTOs;
using HomeVision.Application.Interfaces;
using HomeVision.Application.Responses;
using HomeVision.WebApi.Extensions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace HomeVision.WebApi.Controllers.V1;

/// <summary>Вход через Google. Первые два адреса открывает браузер, поэтому они отвечают переадресацией.</summary>
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/auth/external")]
public class ExternalAuthController(
    IExternalLoginService externalLogin, IExternalCodeService codes, IAuthenticationSchemeProvider schemes) : ApiControllerBase
{
    private const int MaxNameLength = 100;

    /// <summary>Переход на страницу входа Google. Открывать ссылкой, а не через fetch.</summary>
    [HttpGet("google")]
    [ProducesResponseType(StatusCodes.Status302Found)]
    public async Task<IActionResult> Start() =>
        await schemes.GetSchemeAsync(GoogleDefaults.AuthenticationScheme) is null
            ? StatusCode(503, GenericResponse<object>.Fail(503, "Вход через Google не настроен."))
            : Challenge(new AuthenticationProperties { RedirectUri = Url.Action(nameof(Complete)) }, GoogleDefaults.AuthenticationScheme);

    /// <summary>Возврат от Google. Отправляет браузер на страницу сайта /external-login с параметром code или error.</summary>
    [HttpGet("callback")]
    [ProducesResponseType(StatusCodes.Status302Found)]
    public async Task<IActionResult> Complete(CancellationToken cancellationToken)
    {
        var result = await HttpContext.AuthenticateAsync(IdentityConstants.ExternalScheme);
        await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);    // cookie нужна только один раз
        return Redirect(await externalLogin.CompleteAsync(ReadUser(result.Principal), cancellationToken));
    }

    /// <summary>Меняет одноразовый код на JWT.</summary>
    [HttpPost("exchange")]
    [EnableRateLimiting(WebApiRegistration.LoginPolicy)]
    public async Task<ActionResult<GenericResponse<LoginResponse>>> Exchange(ExchangeCodeDto dto, CancellationToken cancellationToken) =>
        ToResponse(await codes.ExchangeAsync(dto, cancellationToken));

    /// <summary>Возвращает null, если Google не назвал человека или не проверил его почту.</summary>
    private static ExternalUserDto? ReadUser(ClaimsPrincipal? google)
    {
        var key = google?.FindFirstValue(ClaimTypes.NameIdentifier);
        var email = google?.FindFirstValue(ClaimTypes.Email);
        if (key is null || email is null
            || !bool.TryParse(google!.FindFirstValue(GoogleLoginRegistration.EmailVerifiedClaim), out var isVerified) || !isVerified)
            return null;

        // Имя видят другие люди в заявках, поэтому почту вместо него не подставляем
        var name = google!.FindFirstValue(ClaimTypes.Name) ?? "Пользователь Google";
        return new ExternalUserDto(key, email, name.Length > MaxNameLength ? name[..MaxNameLength] : name);
    }
}
