using HomeVision.Infrastructure.Identity;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Identity;

namespace HomeVision.WebApi.Extensions;

/// <summary>Вход через Google. Без настроек он выключен, остальное работает (Н-04).</summary>
public static class GoogleLoginRegistration
{
    /// <summary>Проверил ли Google почту. В стандартном наборе данных о человеке этого поля нет.</summary>
    public const string EmailVerifiedClaim = "email_verified";

    public static void AddGoogleLogin(this AuthenticationBuilder authentication, IConfiguration configuration)
    {
        // Временная cookie хранит ответ Google, пока браузер переходит с /signin-google на /auth/external/callback (Б-09)
        authentication.AddCookie(IdentityConstants.ExternalScheme, options =>
        {
            options.Cookie.Name = "HomeVision.External";
            options.ExpireTimeSpan = TimeSpan.FromMinutes(5);
        });

        var clientId = configuration["Google:ClientId"];
        var clientSecret = configuration["Google:ClientSecret"];
        if (string.IsNullOrWhiteSpace(clientId) && string.IsNullOrWhiteSpace(clientSecret))
            return;
        if (string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(clientSecret))
            throw new InvalidOperationException("Для входа через Google нужны обе настройки: Google:ClientId и Google:ClientSecret.");

        authentication.AddGoogle(options =>
        {
            options.ClientId = clientId;
            options.ClientSecret = clientSecret;
            options.SignInScheme = IdentityConstants.ExternalScheme;
            options.BackchannelTimeout = TimeSpan.FromSeconds(15);
            options.ClaimActions.MapJsonKey(EmailVerifiedClaim, "email_verified");

            // Google возвращает человека обычным переходом по ссылке, для него хватает Lax.
            // Значение по умолчанию, None, браузеры принимают только по https, и вход на localhost не работал бы
            options.CorrelationCookie.SameSite = SameSiteMode.Lax;

            // Человек отказался или Google не ответил: возвращаем на сайт, а не показываем 500
            options.Events.OnRemoteFailure = context =>
            {
                context.HttpContext.RequestServices.GetRequiredService<ILogger<GoogleOptions>>()
                    .LogWarning("Google login failed: {ErrorType}", context.Failure?.GetType().Name);
                context.Response.Redirect(
                    context.HttpContext.RequestServices.GetRequiredService<FrontendSettings>().GetExternalLoginUrl("error", "failed"));
                context.HandleResponse();
                return Task.CompletedTask;
            };
        });
    }
}
