using System.Net;
using System.Net.Http.Json;
using HomeVision.Application.Generation;
using HomeVision.Domain.Entities;
using HomeVision.Domain.Planning;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace HomeVision.WebApi.Tests;

public class GenerationQueueTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly object Brief = new { mode = "apartment", apartment = new { totalAreaM2 = 65 } };

    [Fact]
    public async Task PostRuns_GeneratorIsBusy_Returns503UntilItIsFree()
    {
        // Arrange
        using var generator = new BlockedGenerator();
        using var busy = factory.WithWebHostBuilder(b => b.ConfigureTestServices(services =>
        {
            services.AddSingleton<IPlanGenerator>(generator);
            services.AddSingleton(new GenerationQueue(slots: 1, maxWait: TimeSpan.FromMilliseconds(100)));
        }));
        var client = busy.CreateClient();

        // Act
        var first = client.PostAsJsonAsync("/api/v1/runs", Brief);
        Assert.True(await generator.Started.WaitAsync(TimeSpan.FromSeconds(30)));
        var second = await client.PostAsJsonAsync("/api/v1/runs", Brief);
        generator.Finish.Set();
        var third = await client.PostAsJsonAsync("/api/v1/runs", Brief);

        // Assert
        var body = await JsonAssert.GenericResponseAsync(second, HttpStatusCode.ServiceUnavailable);
        Assert.Contains("Сервер занят", Assert.Single(body["errors"]!.AsArray())!.GetValue<string>());
        await JsonAssert.GenericResponseAsync(await first, HttpStatusCode.OK);
        await JsonAssert.GenericResponseAsync(third, HttpStatusCode.OK);
    }

    /// <summary>Работает, пока тест не разрешит закончить.</summary>
    private sealed class BlockedGenerator : IPlanGenerator, IDisposable
    {
        public SemaphoreSlim Started { get; } = new(0);
        public ManualResetEventSlim Finish { get; } = new();
        public GenerationSettings Settings { get; } = new();

        public GenerationResult Generate(Brief brief, long seed, CancellationToken cancellationToken)
        {
            Started.Release();
            Finish.Wait(TimeSpan.FromSeconds(10), cancellationToken);
            return new GenerationResult(GenerationRunStatus.NotFound, [], [], [], 0, IsInterrupted: false);
        }

        public void Dispose()
        {
            Started.Dispose();
            Finish.Dispose();
        }
    }
}
