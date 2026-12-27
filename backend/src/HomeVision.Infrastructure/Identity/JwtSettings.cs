using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace HomeVision.Infrastructure.Identity;

/// <summary>Настройки токена. Одни и те же значения нужны и при создании, и при проверке.</summary>
public record JwtSettings(SymmetricSecurityKey Key, string Issuer, string Audience, int ExpireMinutes)
{
    private const int MinKeyBytes = 32;

    /// <summary>Без верных настроек приложение не запускается (Б-26). Сам ключ в сообщение не попадает.</summary>
    public static JwtSettings Read(IConfiguration configuration)
    {
        var key = Encoding.UTF8.GetBytes(configuration["Jwt:Key"] ?? "");
        if (key.Length < MinKeyBytes)
            throw new InvalidOperationException($"Настройка Jwt:Key обязательна, не короче {MinKeyBytes} байт.");

        var expireMinutes = configuration.GetValue<int>("Jwt:ExpireMinutes");
        if (expireMinutes <= 0)
            throw new InvalidOperationException("Настройка Jwt:ExpireMinutes должна быть больше нуля.");

        return new JwtSettings(
            new SymmetricSecurityKey(key), GetRequired("Jwt:Issuer"), GetRequired("Jwt:Audience"), expireMinutes);

        string GetRequired(string name) => configuration[name] is { Length: > 0 } value
            ? value
            : throw new InvalidOperationException($"Не задана обязательная настройка {name}.");
    }
}
