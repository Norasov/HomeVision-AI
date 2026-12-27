using Microsoft.Extensions.Configuration;

namespace HomeVision.Infrastructure.Email;

/// <summary>Почтовый сервер. Без Smtp:Host приложение работает, а письма ждут в очереди.</summary>
public record SmtpSettings(string Host, int Port, bool UseTls, string UserName, string Password, string From)
{
    public bool IsConfigured => Host != "";

    public static SmtpSettings Read(IConfiguration configuration)
    {
        var smtp = configuration.GetSection("Smtp");
        var settings = new SmtpSettings(
            smtp["Host"] ?? "", smtp.GetValue("Port", 587), smtp.GetValue("UseTls", true),
            smtp["UserName"] ?? "", smtp["Password"] ?? "", smtp["From"] ?? "");
        return settings.IsConfigured && !MimeKit.MailboxAddress.TryParse(settings.From, out _)
            ? throw new InvalidOperationException("Вместе с Smtp:Host нужна настройка Smtp:From — адрес отправителя.")
            : settings;
    }
}
