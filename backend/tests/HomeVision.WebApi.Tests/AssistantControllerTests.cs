using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using HomeVision.Application.Interfaces;
using HomeVision.Infrastructure.Ai;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace HomeVision.WebApi.Tests;

public class AssistantControllerTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Url = "/api/v1/assistant/messages";

    // ИИ-07, ИИ-08
    [Theory]
    [InlineData("Нужен дом", null, "consent")]
    [InlineData("Нужен дом", false, "consent")]
    [InlineData(" ", true, "message")]
    [InlineData(null, true, "message")]
    public async Task Send_WithoutConsentOrMessage_ReturnsBadRequest(string? message, bool? consent, string expected)
    {
        // Arrange, Act
        var response = await factory.CreateClient().PostAsJsonAsync(Url, new { message, consent = consent ?? false });

        // Assert
        var body = await JsonAssert.GenericResponseAsync(response, HttpStatusCode.BadRequest);
        Assert.Contains(expected, Assert.Single(body["errors"]!.AsArray())!.GetValue<string>());
    }

    [Theory]
    [InlineData(2000, HttpStatusCode.ServiceUnavailable)]    // ключа Gemini в тестах нет
    [InlineData(2001, HttpStatusCode.BadRequest)]
    public async Task Send_MessageLength_IsLimited(int length, HttpStatusCode expected)
    {
        // Arrange, Act
        var response = await factory.CreateClient().PostAsJsonAsync(Url, new { message = new string('я', length), consent = true });

        // Assert
        await JsonAssert.GenericResponseAsync(response, expected);
    }

    // Анкета целиком уходит в Gemini, поэтому её размер тоже ограничен
    [Theory]
    [InlineData(30, 7, 4, HttpStatusCode.ServiceUnavailable)]    // ключа Gemini в тестах нет
    [InlineData(31, 7, 4, HttpStatusCode.BadRequest)]
    [InlineData(1, 51, 4, HttpStatusCode.BadRequest)]
    [InlineData(1, 7, 5, HttpStatusCode.BadRequest)]
    public async Task Send_BriefSize_IsLimited(int rooms, int typeLength, int windowSides, HttpStatusCode expected)
    {
        // Arrange: отдельный экземпляр, чтобы не тратить общий лимит запросов класса
        using var limited = factory.WithWebHostBuilder(_ => { });
        var brief = new
        {
            mode = "apartment",
            apartment = new { totalAreaM2 = 65, windowSides = Enumerable.Repeat("north", windowSides) },
            rooms = Enumerable.Repeat(new { type = new string('a', typeLength) }, rooms)
        };

        // Act
        var response = await limited.CreateClient().PostAsJsonAsync(Url, new { message = "Текст", consent = true, brief });

        // Assert
        await JsonAssert.GenericResponseAsync(response, expected);
    }

    // API-25
    [Fact]
    public async Task Send_EleventhRequestInMinute_Returns429()
    {
        // Arrange
        using var limited = factory.WithWebHostBuilder(_ => { });
        var client = limited.CreateClient();

        // Act
        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 11; i++)
            statuses.Add((await client.PostAsJsonAsync(Url, new { message = "Текст", consent = true })).StatusCode);

        // Assert
        Assert.All(statuses.Take(10), s => Assert.Equal(HttpStatusCode.ServiceUnavailable, s));
        Assert.Equal(HttpStatusCode.TooManyRequests, statuses[10]);
    }

    // ПТ-28. Ждёт настоящие 15 секунд: проверяется именно заданный в программе предел
    [Fact]
    public async Task Send_GeminiDoesNotAnswer_Returns503AndGeneratorStillWorks()
    {
        // Arrange
        const string message = "Секретное пожелание";
        using var hanging = factory.WithWebHostBuilder(b => b
            .UseSetting("Gemini:ApiKey", "test-gemini-key")
            .ConfigureTestServices(services => services
                .AddHttpClient<IAiService, GeminiService>()
                .ConfigurePrimaryHttpMessageHandler(() => new HangingHandler())));
        var client = hanging.CreateClient();
        var startedAt = Stopwatch.GetTimestamp();

        // Act
        var assistant = client.PostAsJsonAsync(Url, new { message, consent = true });
        var run = await client.PostAsJsonAsync("/api/v1/runs", new { mode = "apartment", apartment = new { totalAreaM2 = 65 }, seed = "1" });
        var response = await assistant;
        var elapsed = Stopwatch.GetElapsedTime(startedAt);

        // Assert
        await JsonAssert.GenericResponseAsync(response, HttpStatusCode.ServiceUnavailable);
        Assert.InRange(elapsed.TotalSeconds, 14.5, 25);    // запас на загруженный компьютер; без настройки HttpClient ждал бы 100 секунд
        var data = (await JsonAssert.GenericResponseAsync(run, HttpStatusCode.OK))["data"]!;
        Assert.Equal("Success", data["status"]!.GetValue<string>());
        Assert.Contains(factory.Logs.Entries, e => e.Level == LogLevel.Warning && e.Category.EndsWith(nameof(GeminiService)));
        Assert.DoesNotContain(factory.Logs.Entries, e => e.Message.Contains(message) || e.Message.Contains("test-gemini-key"));
    }

    private sealed class HangingHandler : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            throw new InvalidOperationException();
        }
    }
}
