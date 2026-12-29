using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using HomeVision.Infrastructure.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace HomeVision.WebApi.Tests;

public class AuthControllerTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string WrongLogin = "Неверная почта или пароль";

    // ПТ-17
    [Fact]
    public async Task Register_WithRoleAdmin_GetsCustomer()
    {
        // Arrange
        var email = ApiFactory.CreateEmail();
        var request = new { email, password = ApiFactory.UserPassword, fullName = "Гость", role = "Admin", roles = new[] { "Admin" } };

        // Act
        var response = await factory.CreateClient().PostAsJsonAsync("/api/v1/auth/register", request);

        // Assert
        var created = (await JsonAssert.GenericResponseAsync(response, HttpStatusCode.Created))["data"]!;
        Assert.Equal("Customer", Assert.Single(created["roles"]!.AsArray())!.GetValue<string>());
        var me = await (await factory.LoginAsync(email)).GetAsync("/api/v1/auth/me");
        var data = (await JsonAssert.GenericResponseAsync(me, HttpStatusCode.OK))["data"]!;
        Assert.Equal("Customer", Assert.Single(data["roles"]!.AsArray())!.GetValue<string>());
        Assert.Equal((email, "Гость", false),
            (data["email"]!.GetValue<string>(), data["fullName"]!.GetValue<string>(), data["isVerified"]!.GetValue<bool>()));
    }

    // Б-03
    [Theory]
    [InlineData("a@homevision.test", "short1", "Имя", "8")]
    [InlineData("a@homevision.test", "onlyletters", "Имя", "цифр")]
    [InlineData("a@homevision.test", "1234567890", "Имя", "букв")]
    [InlineData("not-an-email", "password-1", "Имя", "email")]
    [InlineData(null, "password-1", "Имя", "email")]
    [InlineData("a@homevision.test", null, "Имя", "password")]
    [InlineData("a@homevision.test", "password-1", " ", "fullName")]
    public async Task Register_InvalidData_ReturnsBadRequest(string? email, string? password, string fullName, string expected)
    {
        // Arrange, Act
        var response = await factory.CreateClient().PostAsJsonAsync("/api/v1/auth/register", new { email, password, fullName });

        // Assert
        var body = await JsonAssert.GenericResponseAsync(response, HttpStatusCode.BadRequest);
        Assert.Contains(expected, Assert.Single(body["errors"]!.AsArray())!.GetValue<string>());
    }

    // Буквы любого алфавита
    [Fact]
    public async Task Register_CyrillicPassword_IsAccepted()
    {
        // Arrange
        var request = new { email = ApiFactory.CreateEmail(), password = "ПАРОЛЬ2026", fullName = "Имя" };

        // Act
        var response = await factory.CreateClient().PostAsJsonAsync("/api/v1/auth/register", request);

        // Assert
        await JsonAssert.GenericResponseAsync(response, HttpStatusCode.Created);
    }

    [Fact]
    public async Task Register_SameEmailInOtherCase_ReturnsOneError()
    {
        // Arrange
        var email = ApiFactory.CreateEmail();
        await factory.CreateUserClientAsync(email);

        // Act
        var response = await factory.CreateClient().PostAsJsonAsync(
            "/api/v1/auth/register", new { email = email.ToUpperInvariant(), password = ApiFactory.UserPassword, fullName = "Другой" });

        // Assert
        var body = await JsonAssert.GenericResponseAsync(response, HttpStatusCode.BadRequest);
        Assert.Contains("уже зарегистрирован", Assert.Single(body["errors"]!.AsArray())!.GetValue<string>());
    }

    // ПТ-18
    [Fact]
    public async Task Login_SixWrongPasswords_LocksEvenCorrectOneUntilLockoutEnds()
    {
        // Arrange
        var email = ApiFactory.CreateEmail();
        await factory.CreateUserClientAsync(email);

        // Act
        var attempts = new List<HttpResponseMessage>();
        for (var i = 0; i < 6; i++)
            attempts.Add(await SendLoginAsync(email, "wrong-password-1"));
        attempts.Add(await SendLoginAsync(email, ApiFactory.UserPassword));
        attempts.Add(await SendLoginAsync(ApiFactory.CreateEmail(), ApiFactory.UserPassword));    // Б-05: неизвестная почта

        // Assert
        foreach (var attempt in attempts)
        {
            var body = await JsonAssert.GenericResponseAsync(attempt, HttpStatusCode.Unauthorized);
            Assert.Equal(WrongLogin, Assert.Single(body["errors"]!.AsArray())!.GetValue<string>());
        }

        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await context.Users.SingleAsync(u => u.Email == email);
        Assert.InRange(user.LockoutEnd!.Value, DateTimeOffset.UtcNow.AddMinutes(14), DateTimeOffset.UtcNow.AddMinutes(15));
        user.LockoutEnd = DateTimeOffset.UtcNow.AddMinutes(-1);
        await context.SaveChangesAsync();
        await JsonAssert.GenericResponseAsync(await SendLoginAsync(email, ApiFactory.UserPassword), HttpStatusCode.OK);
    }

    // API-25
    [Fact]
    public async Task Login_SixthRequestInMinute_Returns429()
    {
        // Arrange
        using var limited = factory.WithWebHostBuilder(b => b.UseSetting("RateLimits:LoginPerMinute", "5"));
        var client = limited.CreateClient();

        // Act
        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 6; i++)
        {
            var response = await client.PostAsJsonAsync(
                "/api/v1/auth/login", new { email = "nobody@homevision.test", password = "wrong-password-1" });
            statuses.Add(response.StatusCode);
        }

        // Assert
        Assert.All(statuses.Take(5), s => Assert.Equal(HttpStatusCode.Unauthorized, s));
        Assert.Equal(HttpStatusCode.TooManyRequests, statuses[5]);
    }

    // Регистрация входит в общий лимит входа: иначе скрипт заполнит базу пользователями
    [Fact]
    public async Task Register_SixthRequestInMinute_Returns429()
    {
        // Arrange
        using var limited = factory.WithWebHostBuilder(b => b.UseSetting("RateLimits:LoginPerMinute", "5"));
        var client = limited.CreateClient();

        // Act
        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 6; i++)
            statuses.Add((await client.PostAsJsonAsync("/api/v1/auth/register", new { })).StatusCode);

        // Assert
        Assert.All(statuses.Take(5), s => Assert.Equal(HttpStatusCode.BadRequest, s));
        Assert.Equal(HttpStatusCode.TooManyRequests, statuses[5]);
    }

    // Б-06, Б-07
    [Fact]
    public async Task Login_CorrectPassword_ReturnsTokenWithClaimsForHour()
    {
        // Arrange
        var email = ApiFactory.CreateEmail();

        // Act
        var client = await factory.CreateUserClientAsync(email);

        // Assert
        var token = new JsonWebToken(client.DefaultRequestHeaders.Authorization!.Parameter);
        Assert.Equal("HS256", token.Alg);
        Assert.InRange(token.ValidTo, DateTime.UtcNow.AddMinutes(59), DateTime.UtcNow.AddMinutes(60));
        Assert.Equal(email, token.GetClaim(ClaimTypes.Email).Value);
        Assert.Equal("Тестовый пользователь", token.GetClaim(ClaimTypes.Name).Value);
        Assert.Equal("Customer", token.GetClaim(ClaimTypes.Role).Value);
        Assert.Equal("false", token.GetClaim("IsVerified").Value);
        Assert.True(Guid.TryParse(token.GetClaim(ClaimTypes.NameIdentifier).Value, out _));
    }

    // Б-08
    [Theory]
    [InlineData(ApiFactory.JwtKey, "HomeVision", "HomeVisionClients", 60, HttpStatusCode.NotFound)]    // токен верный, пользователя нет
    [InlineData(ApiFactory.JwtKey, "HomeVision", "HomeVisionClients", -1, HttpStatusCode.Unauthorized)]
    [InlineData(ApiFactory.JwtKey, "Other", "HomeVisionClients", 60, HttpStatusCode.Unauthorized)]
    [InlineData(ApiFactory.JwtKey, "HomeVision", "Other", 60, HttpStatusCode.Unauthorized)]
    [InlineData("other-signing-key-0123456789-abcdefgh", "HomeVision", "HomeVisionClients", 60, HttpStatusCode.Unauthorized)]
    public async Task GetMe_ForgedOrExpiredToken_IsRejected(
        string key, string issuer, string audience, int expiresInSeconds, HttpStatusCode expected)
    {
        // Arrange
        var now = DateTime.UtcNow;
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            NotBefore = now.AddMinutes(-10),
            IssuedAt = now.AddMinutes(-10),
            Expires = now.AddSeconds(expiresInSeconds),
            Subject = new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "unknown")]),
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)), SecurityAlgorithms.HmacSha256)
        });
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        // Act
        var response = await client.GetAsync("/api/v1/auth/me");

        // Assert
        await JsonAssert.GenericResponseAsync(response, expected);
    }

    [Fact]
    public async Task UpdateProfile_NameAndAuthor_AreSavedTogether()
    {
        // Arrange
        var client = await factory.CreateUserClientAsync();

        // Act
        var updated = await client.PutAsJsonAsync(
            "/api/v1/auth/me/profile", new { fullName = " Новое имя ", displayName = "Студия", bio = "Проекты домов" });
        var onlyName = await client.PutAsJsonAsync("/api/v1/auth/me/profile", new { fullName = "Третье имя" });
        var bioWithoutName = await client.PutAsJsonAsync("/api/v1/auth/me/profile", new { fullName = "Имя", bio = "Текст" });

        // Assert
        var first = (await JsonAssert.GenericResponseAsync(updated, HttpStatusCode.OK))["data"]!;
        Assert.Equal(("Новое имя", "Студия", "Проекты домов"),
            (first["fullName"]!.GetValue<string>(), first["displayName"]!.GetValue<string>(), first["bio"]!.GetValue<string>()));
        var second = (await JsonAssert.GenericResponseAsync(onlyName, HttpStatusCode.OK))["data"]!;
        Assert.Equal(("Третье имя", "Студия"), (second["fullName"]!.GetValue<string>(), second["displayName"]!.GetValue<string>()));
        await JsonAssert.GenericResponseAsync(bioWithoutName, HttpStatusCode.BadRequest);
    }

    // Ж-03
    [Fact]
    public async Task RegisterAndLogin_Always_KeepSecretsOutOfLog()
    {
        // Arrange
        var email = ApiFactory.CreateEmail();

        // Act
        var client = await factory.CreateUserClientAsync(email);
        await SendLoginAsync(email, "wrong-password-1");

        // Assert
        string[] secrets = [email, ApiFactory.UserPassword, "wrong-password-1", client.DefaultRequestHeaders.Authorization!.Parameter!];
        Assert.DoesNotContain(factory.Logs.Entries, e => secrets.Any(s => e.Message.Contains(s, StringComparison.OrdinalIgnoreCase)));
    }

    private Task<HttpResponseMessage> SendLoginAsync(string email, string password) =>
        factory.CreateClient().PostAsJsonAsync("/api/v1/auth/login", new { email, password });
}
