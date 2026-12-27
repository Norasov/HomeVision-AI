using Microsoft.Extensions.Configuration;

namespace HomeVision.Infrastructure.Identity;

/// <summary>Адрес сайта для ссылок в письмах и возврата после входа через Google.</summary>
public record FrontendSettings(string BaseUrl)
{
    /// <summary>Страница сайта, на которую браузер возвращается после Google: ?code=… или ?error=….</summary>
    public string GetExternalLoginUrl(string parameter, string value) => $"{BaseUrl}/external-login?{parameter}={value}";

    /// <summary>Без верного адреса приложение не запускается (Б-26): иначе ссылки в письмах никуда не ведут.</summary>
    public static FrontendSettings Read(IConfiguration configuration) =>
        Uri.TryCreate(configuration["App:FrontendBaseUrl"], UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https"
            ? new FrontendSettings(uri.ToString().TrimEnd('/'))
            : throw new InvalidOperationException("Настройка App:FrontendBaseUrl обязательна: полный адрес сайта с http или https.");
}
