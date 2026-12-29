using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using HomeVision.Infrastructure.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace HomeVision.WebApi.Tests;

/// <summary>Запускает настоящий конвейер API в памяти, вместо PostgreSQL — EF InMemory. Добавляет тестовый контроллер и собирает журнал.</summary>
public class ApiFactory : WebApplicationFactory<Program>
{
    public const string AllowedOrigin = "https://frontend.test";

    public const string JwtKey = "test-only-signing-key-0123456789-abcdef";
    public const string AdminEmail = "admin@homevision.test";
    public const string UserPassword = "test-password-1";

    public LogCollector Logs { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Cors:Origins:0", AllowedOrigin);
        builder.UseSetting("ConnectionStrings:DefaultConnection", "Host=unused");
        builder.UseSetting("ConnectionStrings:Redis", "");
        builder.UseSetting("Database:MigrateOnStartup", "false");    // в User Secrets разработчика может стоять true
        builder.UseSetting("Jwt:Key", JwtKey);
        builder.UseSetting("Admin:Email", AdminEmail);
        builder.UseSetting("Admin:Password", UserPassword);
        builder.UseSetting("RateLimits:LoginPerMinute", "1000");
        builder.UseSetting("RateLimits:SavePerMinute", "1000");
        builder.UseSetting("App:FrontendBaseUrl", AllowedOrigin);
        builder.UseSetting("Smtp:Host", "");
        builder.UseSetting("Gemini:ApiKey", "");    // в User Secrets разработчика может лежать настоящий ключ
        builder.UseSetting("Google:ClientId", "");
        builder.UseSetting("Google:ClientSecret", "");
        // Полный перебор проверяют тесты генератора. Здесь одновременно идёт много запусков, и он упёрся бы в предел времени, если компьютер занят
        builder.UseSetting("Generator:MaxAttempts", "1000");
        builder.UseSetting("Generator:TimeLimitMs", "60000");
        builder.ConfigureLogging(logging => logging.AddProvider(Logs));
        builder.ConfigureTestServices(services =>
        {
            services.AddControllers().AddApplicationPart(typeof(ApiFactory).Assembly);

            var databaseName = Guid.NewGuid().ToString();
            services.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();
            services.AddDbContext<AppDbContext>(options => options.UseInMemoryDatabase(databaseName));

            // Первой: если роли добавятся в базу раньше, InMemory не заполнит справочник комнат
            services.Insert(0, ServiceDescriptor.Singleton<IHostedService, CreateDatabaseService>());
        });
    }

    private sealed class CreateDatabaseService(IServiceScopeFactory scopes) : IHostedService
    {
        public async Task StartAsync(CancellationToken cancellationToken)
        {
            using var scope = scopes.CreateScope();
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.EnsureCreatedAsync(cancellationToken);
        }

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }

    public static string CreateEmail() => $"user-{Guid.NewGuid():N}@homevision.test";

    /// <summary>Регистрирует нового пользователя и возвращает клиент с его токеном.</summary>
    public async Task<HttpClient> CreateUserClientAsync(string? email = null)
    {
        email ??= CreateEmail();
        var response = await CreateClient().PostAsJsonAsync(
            "/api/v1/auth/register", new { email, password = UserPassword, fullName = "Тестовый пользователь" });
        await JsonAssert.GenericResponseAsync(response, HttpStatusCode.Created);
        return await LoginAsync(email);
    }

    public async Task<HttpClient> LoginAsync(string email)
    {
        var client = CreateClient();
        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = UserPassword });
        var body = await JsonAssert.GenericResponseAsync(response, HttpStatusCode.OK);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body["data"]!["token"]!.GetValue<string>());
        return client;
    }
}

public sealed record LogEntry(LogLevel Level, string Category, string Message, Exception? Exception);

public sealed class LogCollector : ILoggerProvider
{
    public ConcurrentQueue<LogEntry> Entries { get; } = new();

    public ILogger CreateLogger(string categoryName) => new Logger(categoryName, Entries);

    public void Dispose()
    {
    }

    private sealed class Logger(string category, ConcurrentQueue<LogEntry> entries) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            entries.Enqueue(new LogEntry(logLevel, category, formatter(state, exception), exception));
    }
}
