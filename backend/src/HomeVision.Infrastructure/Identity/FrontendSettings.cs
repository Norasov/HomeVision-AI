using Microsoft.Extensions.Configuration;

namespace HomeVision.Infrastructure.Identity;

/// <summary>Адрес сайта для ссылок в письмах.</summary>
public record FrontendSettings(string BaseUrl)
{
    /// <summary>Без верного адреса приложение не запускается (Б-26): иначе ссылки в письмах никуда не ведут.</summary>
    public static FrontendSettings Read(IConfiguration configuration) =>
        Uri.TryCreate(configuration["App:FrontendBaseUrl"], UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https"
            ? new FrontendSettings(uri.ToString().TrimEnd('/'))
            : throw new InvalidOperationException("Настройка App:FrontendBaseUrl обязательна: полный адрес сайта с http или https.");
}
