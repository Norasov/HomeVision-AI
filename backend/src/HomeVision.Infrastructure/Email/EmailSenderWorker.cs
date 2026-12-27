using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace HomeVision.Infrastructure.Email;

/// <summary>Каждые 30 секунд отправляет письма из очереди (Ф-01).</summary>
public class EmailSenderWorker(
    IServiceScopeFactory scopeFactory, SmtpSettings settings, ILogger<EmailSenderWorker> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(30);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!settings.IsConfigured)
        {
            logger.LogWarning("Smtp:Host is not set, emails stay in the queue");
            return;
        }

        using var timer = new PeriodicTimer(Interval);
        do
        {
            try
            {
                // DbContext — scoped, а служба одна на всё приложение, поэтому на каждый проход свой scope
                await using var scope = scopeFactory.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<EmailQueue>().SendDueAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                // Например, база недоступна. Без перехвата остановилось бы всё приложение
                logger.LogError(ex, "Email queue pass failed");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
