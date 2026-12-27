using HomeVision.Application.Interfaces;
using HomeVision.Domain.Entities;
using HomeVision.Infrastructure.Data;
using HomeVision.Infrastructure.Email;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;

namespace HomeVision.Infrastructure.Tests;

public class EmailQueueTests
{
    private readonly string _databaseName = Guid.NewGuid().ToString();
    private readonly Mock<IEmailSender> _sender = new();
    private readonly Mock<ILogger<EmailQueue>> _logger = new();

    // ПТ-30
    [Fact]
    public async Task SendDue_SmtpFailsThenWorks_SendsAllOnNextAttempt()
    {
        // Arrange
        await AddAsync(Create("a@homevision.test"), Create("b@homevision.test"));
        SetFailure("a@homevision.test", "b@homevision.test");
        await SendDueAsync();
        var afterFailure = await GetAllAsync();
        _sender.Reset();

        // Act
        await SendDueAsync();    // минута ещё не прошла
        var tooEarly = _sender.Invocations.Count;
        await MakeDueAsync();
        await SendDueAsync();

        // Assert
        Assert.All(afterFailure, m =>
        {
            Assert.Equal((false, 1, "SMTP недоступен", "Текст"), (m.IsSent, m.Attempts, m.LastError, m.Body));
            Assert.InRange(m.NextAttemptAt, DateTime.UtcNow.AddSeconds(50), DateTime.UtcNow.AddSeconds(60));
        });
        Assert.Equal(0, tooEarly);
        Assert.Equal(2, _sender.Invocations.Count);
        Assert.All(await GetAllAsync(), m =>
        {
            Assert.Equal((true, ""), (m.IsSent, m.Body));    // Б-21: в тексте был токен
            Assert.NotNull(m.SentAt);
        });
    }

    // Ф-03
    [Fact]
    public async Task SendDue_OneEmailFails_SendsOthers()
    {
        // Arrange
        await AddAsync(Create("bad@homevision.test"), Create("good@homevision.test"));
        SetFailure("bad@homevision.test");

        // Act
        await SendDueAsync();

        // Assert
        var saved = await GetAllAsync();
        Assert.False(saved.Single(m => m.To == "bad@homevision.test").IsSent);
        Assert.True(saved.Single(m => m.To == "good@homevision.test").IsSent);
    }

    // Ф-02: между пятью попытками четыре паузы
    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 5)]
    [InlineData(2, 30)]
    [InlineData(3, 30)]
    public async Task SendDue_FailedAttempt_IsDelayed(int attemptsBefore, int expectedMinutes)
    {
        // Arrange
        await AddAsync(Create("a@homevision.test", attemptsBefore));
        SetFailure("a@homevision.test");

        // Act
        await SendDueAsync();

        // Assert
        var message = Assert.Single(await GetAllAsync());
        Assert.Equal(attemptsBefore + 1, message.Attempts);
        Assert.InRange(message.NextAttemptAt,
            DateTime.UtcNow.AddMinutes(expectedMinutes).AddSeconds(-10), DateTime.UtcNow.AddMinutes(expectedMinutes));
        VerifyLogged(LogLevel.Warning);
    }

    [Fact]
    public async Task SendDue_FifthFailure_StopsAndLogsError()
    {
        // Arrange
        await AddAsync(Create("a@homevision.test", attempts: 4));
        SetFailure("a@homevision.test");

        // Act
        await SendDueAsync();
        await MakeDueAsync();
        await SendDueAsync();

        // Assert
        Assert.Single(_sender.Invocations);
        var saved = Assert.Single(await GetAllAsync());
        Assert.Equal((false, 5), (saved.IsSent, saved.Attempts));
        VerifyLogged(LogLevel.Error);
    }

    // При остановке приложения попытка не засчитывается
    [Fact]
    public async Task SendDue_ApplicationStops_KeepsAttempts()
    {
        // Arrange
        await AddAsync(Create("a@homevision.test"));
        using var stopping = new CancellationTokenSource();
        _sender.Setup(s => s.SendAsync(It.IsAny<EmailMessage>(), It.IsAny<CancellationToken>()))
            .Returns(() =>
            {
                stopping.Cancel();
                return Task.FromCanceled(stopping.Token);
            });

        // Act
        var exception = await Record.ExceptionAsync(() => SendDueAsync(stopping.Token));

        // Assert
        Assert.IsAssignableFrom<OperationCanceledException>(exception);
        Assert.Equal(0, Assert.Single(await GetAllAsync()).Attempts);
    }

    private static EmailMessage Create(string to, int attempts = 0) => new()
    {
        To = to,
        Subject = "Тема",
        Body = "Текст",
        Attempts = attempts,
        NextAttemptAt = DateTime.UtcNow.AddSeconds(-1)
    };

    private void SetFailure(params string[] addresses) => _sender
        .Setup(s => s.SendAsync(It.Is<EmailMessage>(m => addresses.Contains(m.To)), It.IsAny<CancellationToken>()))
        .ThrowsAsync(new InvalidOperationException("SMTP недоступен"));

    /// <summary>Проверяет уровень записи и то, что в ней нет адреса почты (Ж-03).</summary>
    private void VerifyLogged(LogLevel level) => _logger.Verify(l => l.Log(
        level, It.IsAny<EventId>(), It.Is<It.IsAnyType>((state, _) => !$"{state}".Contains('@')), null,
        It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Once);

    private AppDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(_databaseName).Options);

    private async Task SendDueAsync(CancellationToken cancellationToken = default)
    {
        await using var context = CreateContext();
        await new EmailQueue(context, _sender.Object, _logger.Object).SendDueAsync(cancellationToken);
    }

    private async Task AddAsync(params EmailMessage[] messages)
    {
        await using var context = CreateContext();
        context.AddRange(messages.AsEnumerable());
        await context.SaveChangesAsync();
    }

    private async Task MakeDueAsync()
    {
        await using var context = CreateContext();
        await context.EmailMessages.ForEachAsync(m => m.NextAttemptAt = DateTime.UtcNow.AddSeconds(-1));
        await context.SaveChangesAsync();
    }

    private async Task<List<EmailMessage>> GetAllAsync()
    {
        await using var context = CreateContext();
        return await context.EmailMessages.ToListAsync();
    }
}
