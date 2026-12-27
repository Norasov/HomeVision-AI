using HomeVision.Application.Interfaces;
using HomeVision.Domain.Entities;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace HomeVision.Infrastructure.Email;

public class MailKitEmailSender(SmtpSettings settings) : IEmailSender
{
    private static readonly TimeSpan SendTimeout = TimeSpan.FromSeconds(30);

    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        using var mime = new MimeMessage();
        mime.From.Add(MailboxAddress.Parse(settings.From));
        mime.To.Add(MailboxAddress.Parse(message.To));
        mime.Subject = message.Subject;
        mime.Body = new TextPart("plain") { Text = message.Body };

        // Зависший сервер не должен задерживать остальные письма
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(SendTimeout);

        // Порт 465 шифрует соединение сразу, остальные — командой STARTTLS. Без шифрования — только локальный тестовый сервер
        var security = !settings.UseTls ? SecureSocketOptions.None
            : settings.Port == 465 ? SecureSocketOptions.SslOnConnect
            : SecureSocketOptions.StartTls;

        using var client = new SmtpClient();
        await client.ConnectAsync(settings.Host, settings.Port, security, timeout.Token);
        if (settings.UserName != "")
            await client.AuthenticateAsync(settings.UserName, settings.Password, timeout.Token);
        await client.SendAsync(mime, cancellationToken: timeout.Token);
        await client.DisconnectAsync(quit: true, timeout.Token);
    }
}
