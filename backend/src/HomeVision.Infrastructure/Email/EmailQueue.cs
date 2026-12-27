using HomeVision.Application.Interfaces;
using HomeVision.Domain.Entities;
using HomeVision.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HomeVision.Infrastructure.Email;

/// <summary>Один проход по очереди писем (Ф-02, Ф-03).</summary>
public class EmailQueue(AppDbContext context, IEmailSender sender, ILogger<EmailQueue> logger)
{
    private const int BatchSize = 50;
    private const int MaxAttempts = 5;

    // Паузы после первой, второй и следующих неудач. В ТЗ их три, перед пятой попыткой последняя повторяется
    private static readonly int[] DelayMinutes = [1, 5, 30, 30];

    // shortcut: рассчитано на один экземпляр API, при нескольких выбирать письма через FOR UPDATE SKIP LOCKED
    public async Task SendDueAsync(CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var messages = await context.EmailMessages
            .Where(m => !m.IsSent && m.Attempts < MaxAttempts && m.NextAttemptAt <= now)
            .OrderBy(m => m.NextAttemptAt)
            .Take(BatchSize)
            .ToListAsync(cancellationToken);

        foreach (var message in messages)
        {
            try
            {
                await sender.SendAsync(message, cancellationToken);
                message.IsSent = true;
                message.SentAt = DateTime.UtcNow;
                message.Body = "";    // в тексте был токен сброса (Б-21)
                logger.LogInformation("Email {EmailId} sent", message.Id);
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                RegisterFailure(message, ex);
            }

            // Сразу после каждого письма, чтобы сбой на следующем не привёл к повторной отправке
            await context.SaveChangesAsync(CancellationToken.None);
        }
    }

    private void RegisterFailure(EmailMessage message, Exception exception)
    {
        message.Attempts++;
        message.LastError = exception.Message;

        // Текст ошибки остаётся в базе: почтовый сервер часто повторяет в нём адрес, а в журнале адресов быть не должно (Ж-03)
        var errorType = exception.GetType().Name;
        if (message.Attempts < MaxAttempts)
        {
            message.NextAttemptAt = DateTime.UtcNow.AddMinutes(DelayMinutes[message.Attempts - 1]);
            logger.LogWarning("Email {EmailId} attempt {Attempt} failed: {ErrorType}", message.Id, message.Attempts, errorType);
        }
        else
        {
            logger.LogError("Email {EmailId} is not sent after {Attempts} attempts: {ErrorType}", message.Id, message.Attempts, errorType);
        }
    }
}
