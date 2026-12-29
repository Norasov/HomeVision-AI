using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;

namespace HomeVision.WebApi.Tests;

public class PipelineTests
{
    private const string ForeignOrigin = "https://evil.test";
    private const string AllowOrigin = "Access-Control-Allow-Origin";

    // ПТ-08
    [Fact]
    public async Task AnyRequest_UnhandledException_Returns500WithCorsAndLogsError()
    {
        // Arrange
        using var factory = new ApiFactory();
        var request = CreateRequest(HttpMethod.Get, "/api/v1/failing", ApiFactory.AllowedOrigin);

        // Act
        var response = await factory.CreateClient().SendAsync(request);

        // Assert
        await JsonAssert.GenericResponseAsync(response, HttpStatusCode.InternalServerError);
        Assert.DoesNotContain(FailingController.SecretText, await response.Content.ReadAsStringAsync());
        Assert.Equal(ApiFactory.AllowedOrigin, GetHeader(response, AllowOrigin));
        var error = Assert.Single(factory.Logs.Entries, e => e.Level == LogLevel.Error);
        Assert.Equal(FailingController.SecretText, error.Exception?.Message);
        // Журнал запросов стоит снаружи и видит итоговый статус (API-19)
        Assert.Contains(factory.Logs.Entries, e => e.Message.Contains("GET /api/v1/failing") && e.Message.Contains("500"));
    }

    // ПТ-09
    [Theory]
    [InlineData(ApiFactory.AllowedOrigin, ApiFactory.AllowedOrigin)]
    [InlineData(ForeignOrigin, null)]
    public async Task PostRuns_FromOrigin_ReturnsCorsHeaderOnlyForAllowed(string origin, string? expected)
    {
        // Arrange
        using var factory = new ApiFactory();
        var request = CreateRequest(HttpMethod.Post, "/api/v1/runs", origin);
        request.Content = JsonContent.Create(new { mode = "house" });

        // Act
        var response = await factory.CreateClient().SendAsync(request);

        // Assert
        Assert.Equal(expected, GetHeader(response, AllowOrigin));
    }

    // ПТ-09: предварительный запрос браузера
    [Theory]
    [InlineData(ApiFactory.AllowedOrigin, ApiFactory.AllowedOrigin, "600")]
    [InlineData(ForeignOrigin, null, null)]
    public async Task PreflightRuns_FromOrigin_AllowsOnlyConfigured(string origin, string? expected, string? maxAge)
    {
        // Arrange
        using var factory = new ApiFactory();
        var request = CreateRequest(HttpMethod.Options, "/api/v1/runs", origin);
        request.Headers.Add("Access-Control-Request-Method", "POST");

        // Act
        var response = await factory.CreateClient().SendAsync(request);

        // Assert
        Assert.Equal(expected, GetHeader(response, AllowOrigin));
        Assert.Equal(maxAge, GetHeader(response, "Access-Control-Max-Age"));
    }

    [Fact]
    public async Task GetDemo_FromForeignOrigin_IsPublic()
    {
        // Arrange
        using var factory = new ApiFactory();
        var request = CreateRequest(HttpMethod.Get, "/api/v1/demo/apartment", ForeignOrigin);

        // Act
        var response = await factory.CreateClient().SendAsync(request);

        // Assert
        Assert.Equal("*", GetHeader(response, AllowOrigin));
        Assert.Null(GetHeader(response, "Access-Control-Allow-Credentials"));
    }

    // API-21, API-24, API-25: без доверенного прокси заголовок X-Forwarded-For не обходит ограничение
    [Fact]
    public async Task PostRuns_EleventhRequestInMinute_Returns429WithCors()
    {
        // Arrange
        using var factory = new ApiFactory();
        var client = factory.CreateClient();
        var responses = new List<HttpResponseMessage>();

        // Act
        for (var i = 1; i <= 11; i++)
        {
            var request = CreateRequest(HttpMethod.Post, "/api/v1/runs", ApiFactory.AllowedOrigin);
            request.Headers.Add("X-Forwarded-For", $"203.0.113.{i}");
            request.Content = JsonContent.Create(new { });
            responses.Add(await client.SendAsync(request));
        }

        // Assert
        Assert.All(responses.Take(10), r => Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode));
        await JsonAssert.GenericResponseAsync(responses[10], HttpStatusCode.TooManyRequests);
        Assert.Equal(ApiFactory.AllowedOrigin, GetHeader(responses[10], AllowOrigin));
        Assert.Contains(factory.Logs.Entries, e => e.Level == LogLevel.Warning && e.Message.Contains("429"));
    }

    // Каждый из этих запросов записывает в базу целый план
    [Theory]
    [InlineData("/api/v1/projects")]
    [InlineData("/api/v1/projects/00000000-0000-0000-0000-000000000001/versions")]
    [InlineData("/api/v1/listings/00000000-0000-0000-0000-000000000001/copy")]
    public async Task PostSavingPlan_OverLimit_Returns429(string path)
    {
        // Arrange
        using var factory = new ApiFactory();
        using var limited = factory.WithWebHostBuilder(b => b.UseSetting("RateLimits:SavePerMinute", "2"));
        var client = limited.CreateClient();

        // Act
        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 3; i++)
            statuses.Add((await client.PostAsJsonAsync(path, new { })).StatusCode);

        // Assert
        Assert.DoesNotContain(HttpStatusCode.TooManyRequests, statuses.Take(2));
        Assert.Equal(HttpStatusCode.TooManyRequests, statuses[2]);
    }

    [Theory]
    [InlineData("GET", "/api/v1/unknown", HttpStatusCode.NotFound)]
    [InlineData("GET", "/api/v2/demo/apartment", HttpStatusCode.NotFound)]
    [InlineData("DELETE", "/api/v1/demo/apartment", HttpStatusCode.MethodNotAllowed)]
    [InlineData("POST", "/api/v1/runs", HttpStatusCode.UnsupportedMediaType)]
    public async Task AnyRequest_NotMatchingApi_ReturnsGenericResponse(string method, string path, HttpStatusCode expected)
    {
        // Arrange
        using var factory = new ApiFactory();
        var request = CreateRequest(new HttpMethod(method), path, ApiFactory.AllowedOrigin);
        if (method == "POST")
            request.Content = new StringContent("mode=house");

        // Act
        var response = await factory.CreateClient().SendAsync(request);

        // Assert
        await JsonAssert.GenericResponseAsync(response, expected);
    }

    [Fact]
    public async Task GetDemo_Always_ReportsSupportedVersions()
    {
        // Arrange
        using var factory = new ApiFactory();

        // Act
        var response = await factory.CreateClient().GetAsync("/api/v1/demo/apartment");

        // Assert
        Assert.Equal("1.0", GetHeader(response, "api-supported-versions"));
    }

    [Theory]
    [InlineData("Development", HttpStatusCode.OK)]
    [InlineData("Production", HttpStatusCode.NotFound)]    // Д-07
    public async Task GetSwagger_ByEnvironment_IsOpenOnlyInDevelopment(string environment, HttpStatusCode expected)
    {
        // Arrange
        using var factory = new ApiFactory();
        using var configured = factory.WithWebHostBuilder(b => b.UseEnvironment(environment));

        // Act
        var response = await configured.CreateClient().GetAsync("/swagger/v1/swagger.json");

        // Assert
        Assert.Equal(expected, response.StatusCode);
        if (expected == HttpStatusCode.OK)
            Assert.Contains("\"/api/v1/demo/apartment\"", await response.Content.ReadAsStringAsync());
    }

    // Б-26
    [Theory]
    [InlineData("Cors:Origins:0", null, "Cors:Origins")]
    [InlineData("ConnectionStrings:DefaultConnection", null, "ConnectionStrings:DefaultConnection")]
    [InlineData("Jwt:Key", null, "Jwt:Key")]
    [InlineData("Jwt:Key", "31-bytes-is-one-less-than-neede", "Jwt:Key")]
    [InlineData("App:FrontendBaseUrl", null, "App:FrontendBaseUrl")]
    [InlineData("App:FrontendBaseUrl", "homevision.test", "App:FrontendBaseUrl")]
    [InlineData("Smtp:Host", "smtp.homevision.test", "Smtp:From")]
    [InlineData("Admin:Password", null, "Admin:Password")]
    [InlineData("Admin:Password", "short", "Admin:Password")]
    public void Start_InvalidRequiredSetting_FailsAndNamesIt(string key, string? value, string expected)
    {
        // Arrange
        using var factory = new ApiFactory();
        using var configured = factory.WithWebHostBuilder(b => b.UseEnvironment("Production").UseSetting(key, value));

        // Act
        var exception = Record.Exception(() => configured.CreateClient());

        // Assert
        Assert.Contains(expected, exception?.Message);
    }

    private static HttpRequestMessage CreateRequest(HttpMethod method, string path, string origin)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Add("Origin", origin);
        return request;
    }

    private static string? GetHeader(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out var values) ? string.Join(",", values) : null;
}
