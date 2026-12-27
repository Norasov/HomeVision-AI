using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using HomeVision.Infrastructure.Data;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace HomeVision.WebApi.Tests;

/// <summary>Настоящий обработчик входа через Google, но вместо серверов Google отвечает <see cref="FakeGoogle"/> (Т-В).</summary>
public class GoogleApiFactory : ApiFactory
{
    public const string ClientSecret = "test-google-secret";

    public FakeGoogle Google { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("Google:ClientId", "test-client");
        builder.UseSetting("Google:ClientSecret", ClientSecret);
        builder.ConfigureTestServices(services => services.Configure<GoogleOptions>(
            GoogleDefaults.AuthenticationScheme, options => options.BackchannelHttpHandler = Google));
    }
}

public sealed class FakeGoogle : HttpMessageHandler
{
    public const string AccessToken = "google-access-token";

    public JsonObject User { get; set; } = [];

    public bool IsDown { get; set; }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (IsDown)
            throw new HttpRequestException("Google недоступен");

        JsonObject body = request.Method == HttpMethod.Post
            ? new() { ["access_token"] = AccessToken, ["token_type"] = "Bearer", ["expires_in"] = 3600 }
            : (JsonObject)User.DeepClone();
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(body) });
    }
}

public class GoogleLoginTests(GoogleApiFactory factory) : IClassFixture<GoogleApiFactory>
{
    private const string External = "/api/v1/auth/external";
    private const string ReturnPage = $"{ApiFactory.AllowedOrigin}/external-login";

    // Б-23
    [Fact]
    public async Task Login_NewGoogleUser_CreatesCustomerAndReturnsOneTimeCode()
    {
        // Arrange
        var email = ApiFactory.CreateEmail();
        factory.Google.User = CreateGoogleUser(email);

        // Act
        var returnUrl = await LoginAsync();
        var first = await ExchangeAsync(GetParameter(returnUrl, "code"));
        var second = await ExchangeAsync(GetParameter(returnUrl, "code"));

        // Assert
        Assert.StartsWith($"{ReturnPage}?code=", returnUrl);
        var data = (await JsonAssert.GenericResponseAsync(first, HttpStatusCode.OK))["data"]!;
        Assert.Equal((email, "Анна Иванова", "Customer"), (data["user"]!["email"]!.GetValue<string>(),
            data["user"]!["fullName"]!.GetValue<string>(), Assert.Single(data["user"]!["roles"]!.AsArray())!.GetValue<string>()));
        Assert.DoesNotContain(data["token"]!.GetValue<string>(), returnUrl);    // JWT не попадает в адрес
        await JsonAssert.GenericResponseAsync(second, HttpStatusCode.BadRequest);

        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", data["token"]!.GetValue<string>());
        await JsonAssert.GenericResponseAsync(await client.GetAsync("/api/v1/auth/me"), HttpStatusCode.OK);
    }

    // Человек узнаётся по Id Google: почту в аккаунте Google можно сменить
    [Fact]
    public async Task Login_SameGoogleAccountAgain_ReturnsSameUser()
    {
        // Arrange
        var user = CreateGoogleUser(ApiFactory.CreateEmail());
        factory.Google.User = user;
        var firstId = await GetUserIdAsync(await LoginAsync());
        user["email"] = ApiFactory.CreateEmail();

        // Act
        var secondId = await GetUserIdAsync(await LoginAsync());

        // Assert
        Assert.Equal(firstId, secondId);
    }

    // Б-24
    [Fact]
    public async Task Login_EmailOfLocalAccount_IsNotLinked()
    {
        // Arrange
        var email = ApiFactory.CreateEmail();
        await factory.CreateUserClientAsync(email);
        factory.Google.User = CreateGoogleUser(email.ToUpperInvariant());

        // Act
        var returnUrl = await LoginAsync();

        // Assert
        Assert.Equal($"{ReturnPage}?error=email-taken", returnUrl);
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await context.Users.SingleAsync(u => u.Email == email);
        Assert.False(await context.UserLogins.AnyAsync(l => l.UserId == user.Id));
        await factory.LoginAsync(email);    // вход по паролю по-прежнему работает
    }

    // Иначе можно занять чужую почту, не владея ею
    [Theory]
    [InlineData(false)]
    [InlineData(null)]
    public async Task Login_EmailNotVerifiedByGoogle_IsRejected(bool? isVerified)
    {
        // Arrange
        var email = ApiFactory.CreateEmail();
        factory.Google.User = CreateGoogleUser(email);
        factory.Google.User["email_verified"] = isVerified;

        // Act
        var returnUrl = await LoginAsync();

        // Assert
        Assert.Equal($"{ReturnPage}?error=failed", returnUrl);
        using var scope = factory.Services.CreateScope();
        Assert.False(await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.AnyAsync(u => u.Email == email));
    }

    // Н-04. Человек отказался, Google не ответил или запрос подделан: это не ошибка 500
    [Fact]
    public async Task Login_GoogleRefusesOrIsDown_ReturnsToSiteWithError()
    {
        // Arrange
        factory.Google.User = CreateGoogleUser(ApiFactory.CreateEmail());
        var errorsBefore = CountErrors();

        // Act
        var declined = await LoginAsync(state => $"/signin-google?error=access_denied&state={state}");
        var forged = await LoginAsync(_ => "/signin-google?code=google-code&state=forged");
        factory.Google.IsDown = true;
        var down = await LoginAsync();
        factory.Google.IsDown = false;
        var withoutGoogle = await CreateBrowser().GetAsync($"{External}/callback");

        // Assert
        Assert.All(new[] { declined, forged, down, withoutGoogle.Headers.Location!.OriginalString },
            url => Assert.Equal($"{ReturnPage}?error=failed", url));
        Assert.Equal(errorsBefore, CountErrors());

        int CountErrors() => factory.Logs.Entries.Count(e => e.Level >= LogLevel.Error);
    }

    [Theory]
    [InlineData("unknown", HttpStatusCode.BadRequest)]
    [InlineData(null, HttpStatusCode.BadRequest)]
    public async Task Exchange_WrongCode_ReturnsError(string? code, HttpStatusCode expected)
    {
        // Arrange, Act
        var response = await ExchangeAsync(code);

        // Assert
        await JsonAssert.GenericResponseAsync(response, expected);
    }

    // Ж-03, ПТ-38
    [Fact]
    public async Task Login_Always_KeepsSecretsOutOfLog()
    {
        // Arrange
        var email = ApiFactory.CreateEmail();
        factory.Google.User = CreateGoogleUser(email);

        // Act
        var code = GetParameter(await LoginAsync(), "code")!;
        var body = await JsonAssert.GenericResponseAsync(await ExchangeAsync(code), HttpStatusCode.OK);

        // Assert
        string[] secrets = [email, code, body["data"]!["token"]!.GetValue<string>(), FakeGoogle.AccessToken, GoogleApiFactory.ClientSecret, "google-code"];
        var logs = factory.Logs.Entries.Where(IsWrittenOnServer).Select(e => e.Message + e.Exception).ToList();
        Assert.All(secrets, secret => Assert.DoesNotContain(logs, message => message.Contains(secret)));

        // Уровни из appsettings.json: сборщик журнала в тестах получает и то, что на сервере отключено
        static bool IsWrittenOnServer(LogEntry entry) =>
            entry.Level >= (entry.Category.StartsWith("Microsoft.AspNetCore") || entry.Category.StartsWith("Microsoft.EntityFrameworkCore")
                ? LogLevel.Warning
                : LogLevel.Information);
    }

    /// <summary>Проходит переадресации так же, как браузер, и возвращает последний адрес — страницу сайта.</summary>
    private async Task<string> LoginAsync(Func<string, string>? answerOfGoogle = null)
    {
        var browser = CreateBrowser();
        var start = await browser.GetAsync($"{External}/google");
        Assert.Equal(HttpStatusCode.Redirect, start.StatusCode);
        var google = start.Headers.Location!;
        Assert.Equal("accounts.google.com", google.Host);
        Assert.Equal("https://localhost/signin-google", GetParameter(google.OriginalString, "redirect_uri"));

        var state = Uri.EscapeDataString(GetParameter(google.OriginalString, "state")!);
        var url = answerOfGoogle?.Invoke(state) ?? $"/signin-google?code=google-code&state={state}";
        while (!url.StartsWith(ApiFactory.AllowedOrigin))
        {
            var response = await browser.GetAsync(url);
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            url = response.Headers.Location!.OriginalString;
        }

        return url;
    }

    private HttpClient CreateBrowser() => factory.CreateClient(
        new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, BaseAddress = new Uri("https://localhost") });

    private Task<HttpResponseMessage> ExchangeAsync(string? code) =>
        factory.CreateClient().PostAsJsonAsync($"{External}/exchange", new { code });

    private async Task<string> GetUserIdAsync(string returnUrl)
    {
        var body = await JsonAssert.GenericResponseAsync(await ExchangeAsync(GetParameter(returnUrl, "code")), HttpStatusCode.OK);
        return body["data"]!["user"]!["id"]!.GetValue<string>();
    }

    private static string? GetParameter(string url, string name) =>
        QueryHelpers.ParseQuery(new Uri(url).Query).TryGetValue(name, out var value) ? value.ToString() : null;

    private static JsonObject CreateGoogleUser(string email) => new()
    {
        ["sub"] = Guid.NewGuid().ToString("N"),
        ["name"] = "Анна Иванова",
        ["email"] = email,
        ["email_verified"] = true
    };
}

public class GoogleUnavailableTests
{
    private const string External = "/api/v1/auth/external";

    [Fact]
    public async Task Start_GoogleNotConfigured_Returns503AndPasswordLoginWorks()
    {
        // Arrange
        using var factory = new ApiFactory();

        // Act
        var response = await factory.CreateClient().GetAsync($"{External}/google");

        // Assert
        await JsonAssert.GenericResponseAsync(response, HttpStatusCode.ServiceUnavailable);
        await factory.CreateUserClientAsync();
    }

    // К-05: без Redis вход через Google недоступен, но не ломается
    [Fact]
    public async Task Exchange_RedisIsDown_Returns503AndLogsWarning()
    {
        // Arrange
        using var factory = new RedisDownFactory();

        // Act
        var response = await factory.CreateClient().PostAsJsonAsync($"{External}/exchange", new { code = "any" });

        // Assert
        await JsonAssert.GenericResponseAsync(response, HttpStatusCode.ServiceUnavailable);
        Assert.Contains(factory.Logs.Entries, e => e.Level == LogLevel.Warning && e.Category.EndsWith("ExternalCodeService"));
    }

    // Б-26: половина настроек — это ошибка, а не «Google выключен»
    [Fact]
    public void Start_ClientIdWithoutSecret_StopsApplication()
    {
        // Arrange
        using var factory = new ApiFactory();
        using var broken = factory.WithWebHostBuilder(builder => builder.UseSetting("Google:ClientId", "test-client"));

        // Act
        var exception = Record.Exception(() => broken.CreateClient());

        // Assert
        Assert.Contains("Google:ClientSecret", Assert.IsType<InvalidOperationException>(exception).Message);
    }
}
