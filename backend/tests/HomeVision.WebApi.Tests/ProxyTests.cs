using System.Net;
using Microsoft.AspNetCore.Hosting;

namespace HomeVision.WebApi.Tests;

/// <summary>Как на сервере: среда Production, перед API стоит Nginx (ПТ-37).</summary>
public class ProxyTests : IClassFixture<ProxyTests.ProductionFactory>
{
    private const string Nginx = "10.77.0.1";

    private readonly ProductionFactory _factory;

    public ProxyTests(ProductionFactory factory) => _factory = factory;

    public class ProductionFactory : ApiFactory
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.UseEnvironment("Production");
            builder.UseSetting("HTTPS_PORT", "443");
            builder.UseSetting("ForwardedHeaders:KnownProxies:0", Nginx);
            builder.UseSetting("RateLimits:LoginPerMinute", "5");
        }
    }

    // API-21: по https переадресации нет, поэтому она не зацикливается. Чужому адресу заголовок не помогает
    [Theory]
    [InlineData(Nginx, "https", 200)]
    [InlineData(Nginx, "http", 307)]
    [InlineData("203.0.113.9", "https", 307)]
    public async Task GetDemo_BehindProxy_RedirectsOnlyHttp(string remoteAddress, string scheme, int expected)
    {
        // Arrange, Act
        var context = await SendAsync("GET", "/api/v1/demo/apartment", remoteAddress, scheme);

        // Assert
        Assert.Equal(expected, context.Response.StatusCode);
        if (expected == 307)
            Assert.Equal("https://api.homevision.test/api/v1/demo/apartment", context.Response.Headers.Location);
    }

    [Fact]
    public async Task GetSwagger_BehindProxy_IsClosed()
    {
        // Arrange, Act
        var context = await SendAsync("GET", "/swagger/v1/swagger.json", Nginx, "https");

        // Assert
        Assert.Equal(404, context.Response.StatusCode);
    }

    // API-25: за прокси лимит считается для каждого человека отдельно
    [Fact]
    public async Task Login_TwoVisitorsBehindProxy_HaveSeparateLimits()
    {
        // Arrange
        for (var i = 0; i < 5; i++)
            await SendAsync("POST", "/api/v1/auth/login", Nginx, "https", visitor: "198.51.100.1");

        // Act
        var first = await SendAsync("POST", "/api/v1/auth/login", Nginx, "https", visitor: "198.51.100.1");
        var second = await SendAsync("POST", "/api/v1/auth/login", Nginx, "https", visitor: "198.51.100.2");

        // Assert
        Assert.Equal(((int)HttpStatusCode.TooManyRequests, (int)HttpStatusCode.UnsupportedMediaType),
            (first.Response.StatusCode, second.Response.StatusCode));
    }

    private Task<Microsoft.AspNetCore.Http.HttpContext> SendAsync(
        string method, string path, string remoteAddress, string scheme, string visitor = "198.51.100.7") =>
        _factory.Server.SendAsync(context =>
        {
            context.Connection.RemoteIpAddress = IPAddress.Parse(remoteAddress);
            context.Request.Method = method;
            context.Request.Scheme = "http";
            context.Request.Host = new("api.homevision.test");
            context.Request.Path = path;
            context.Request.Headers["X-Forwarded-For"] = visitor;
            context.Request.Headers["X-Forwarded-Proto"] = scheme;
        });
}
