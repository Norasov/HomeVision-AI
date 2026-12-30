using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;
using static HomeVision.WebApi.Tests.MarketplaceClient;

namespace HomeVision.WebApi.Tests;

/// <summary>Настоящий клиент Redis, но по этому адресу никто не отвечает.</summary>
public class RedisDownFactory : ProjectApiFactory
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("ConnectionStrings:Redis", "127.0.0.1:1");
    }
}

public class RedisDownTests(RedisDownFactory factory) : IClassFixture<RedisDownFactory>
{
    // ПТ-33, К-05, Н-04
    [Fact]
    public async Task Marketplace_RedisIsDown_WorksAndLogsWarning()
    {
        // Arrange
        var author = await factory.CreateUserClientAsync();
        var id = await factory.PublishAsync(author, "Дом", "дача");

        // Act
        var update = await author.PutAsJsonAsync($"{Listings}/{id}", new { title = "Новое имя", tags = new[] { "дача" } });
        var search = await factory.CreateClient().GetAsync($"{Listings}?tag=дача");
        var single = await factory.CreateClient().GetAsync($"{Listings}/{id}");
        var tags = await factory.CreateClient().GetAsync("/api/v1/tags");

        // Assert
        await JsonAssert.GenericResponseAsync(update, HttpStatusCode.OK);
        var found = Assert.Single((await JsonAssert.GenericResponseAsync(search, HttpStatusCode.OK))["data"]!.AsArray())!;
        Assert.Equal("Новое имя", found["title"]!.GetValue<string>());
        await JsonAssert.GenericResponseAsync(single, HttpStatusCode.OK);
        await JsonAssert.GenericResponseAsync(tags, HttpStatusCode.OK);
        Assert.Contains(factory.Logs.Entries, e => e.Level == LogLevel.Warning && e.Category.EndsWith("ListingCache"));
        Assert.DoesNotContain(factory.Logs.Entries, e => e.Level >= LogLevel.Error);
    }

    // ПТ-77 без Redis
    [Fact]
    public Task Publish_ThenRepaintProject_ListingKeepsFirstLook() => ListingsControllerTests.CheckListingKeepsLookAsync(factory);
}
