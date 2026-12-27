using HomeVision.Domain.Entities;

namespace HomeVision.Application.Interfaces;

/// <summary>Отправляет одно письмо. Если не получилось, бросает исключение: повтором занимается очередь.</summary>
public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken);
}
