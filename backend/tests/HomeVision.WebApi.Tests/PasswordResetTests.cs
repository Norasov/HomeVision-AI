using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using HomeVision.Domain.Entities;
using HomeVision.Infrastructure.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace HomeVision.WebApi.Tests;

public class PasswordResetTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string NewPassword = "new-password-2";

    // ПТ-29
    [Fact]
    public async Task ForgotPassword_KnownAndUnknownEmail_SameAnswerAndOneEmail()
    {
        // Arrange
        var email = await RegisterAsync();
        var unknown = ApiFactory.CreateEmail();

        // Act
        var forKnown = await ForgotAsync(email);
        var forUnknown = await ForgotAsync(unknown);

        // Assert
        var body = await JsonAssert.GenericResponseAsync(forKnown, HttpStatusCode.OK);
        Assert.Equal("Если адрес зарегистрирован, мы отправили письмо", body["message"]!.GetValue<string>());
        Assert.Equal(await forKnown.Content.ReadAsStringAsync(), await forUnknown.Content.ReadAsStringAsync());
        Assert.Single(await GetEmailsAsync(email));
        Assert.Empty(await GetEmailsAsync(unknown));
    }

    // ПТ-29, Б-20
    [Fact]
    public async Task ResetPassword_LinkUsedTwice_WorksOnce()
    {
        // Arrange
        var email = await RegisterAsync();
        await ForgotAsync(email);
        var (userId, token) = await GetLinkAsync(email);

        // Act
        var first = await ResetAsync(userId, token, NewPassword);
        var second = await ResetAsync(userId, token, "other-password-3");

        // Assert
        await JsonAssert.GenericResponseAsync(first, HttpStatusCode.OK);
        await AssertInvalidLinkAsync(second);
        Assert.Equal(HttpStatusCode.OK, await LoginAsync(email, NewPassword));
        Assert.Equal(HttpStatusCode.Unauthorized, await LoginAsync(email, ApiFactory.UserPassword));
    }

    // Согласовано с автором: сброс по ссылке из письма снимает блокировку входа
    [Fact]
    public async Task ResetPassword_LockedUser_CanLoginAtOnce()
    {
        // Arrange
        var email = await RegisterAsync();
        for (var i = 0; i < 5; i++)
            await LoginAsync(email, "wrong-password-1");
        var locked = await LoginAsync(email, ApiFactory.UserPassword);
        await ForgotAsync(email);
        var (userId, token) = await GetLinkAsync(email);

        // Act
        await ResetAsync(userId, token, NewPassword);

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, locked);
        Assert.Equal(HttpStatusCode.OK, await LoginAsync(email, NewPassword));
    }

    [Fact]
    public async Task ResetPassword_WeakPassword_ReturnsErrorAndKeepsLink()
    {
        // Arrange
        var email = await RegisterAsync();
        await ForgotAsync(email);
        var (userId, token) = await GetLinkAsync(email);

        // Act
        var weak = await ResetAsync(userId, token, "short1");
        var strong = await ResetAsync(userId, token, NewPassword);

        // Assert
        var body = await JsonAssert.GenericResponseAsync(weak, HttpStatusCode.BadRequest);
        Assert.Contains("8", Assert.Single(body["errors"]!.AsArray())!.GetValue<string>());
        await JsonAssert.GenericResponseAsync(strong, HttpStatusCode.OK);
    }

    // По ответу нельзя узнать, существует ли пользователь
    [Fact]
    public async Task ResetPassword_WrongLink_ReturnsSameError()
    {
        // Arrange
        var (email, other) = (await RegisterAsync(), await RegisterAsync());
        await ForgotAsync(email);
        await ForgotAsync(other);
        var (userId, token) = await GetLinkAsync(email);
        var (otherId, _) = await GetLinkAsync(other);

        // Act, Assert
        await AssertInvalidLinkAsync(await ResetAsync("unknown", token, NewPassword));
        await AssertInvalidLinkAsync(await ResetAsync(otherId, token, NewPassword));
        await AssertInvalidLinkAsync(await ResetAsync(userId, "не токен", NewPassword));
        await AssertInvalidLinkAsync(await ResetAsync(userId, token[..^4], NewPassword));
    }

    // Б-20
    [Fact]
    public void ResetToken_Always_LivesOneHour()
    {
        // Arrange, Act
        var options = factory.Services.GetRequiredService<IOptions<DataProtectionTokenProviderOptions>>().Value;

        // Assert
        Assert.Equal(TimeSpan.FromHours(1), options.TokenLifespan);
    }

    // Б-22
    [Fact]
    public async Task ForgotPassword_Always_StoresProtectionKeysInDatabase()
    {
        // Arrange
        var email = await RegisterAsync();

        // Act
        await ForgotAsync(email);

        // Assert
        using var scope = factory.Services.CreateScope();
        Assert.NotEmpty(await scope.ServiceProvider.GetRequiredService<AppDbContext>().DataProtectionKeys.ToListAsync());
    }

    // Ж-03
    [Fact]
    public async Task ResetPassword_Always_KeepsSecretsOutOfLog()
    {
        // Arrange
        var email = await RegisterAsync();
        await ForgotAsync(email);
        var (userId, token) = await GetLinkAsync(email);

        // Act
        await ResetAsync(userId, token, NewPassword);

        // Assert
        Assert.DoesNotContain(factory.Logs.Entries,
            e => new[] { email, token, NewPassword }.Any(s => e.Message.Contains(s, StringComparison.OrdinalIgnoreCase)));
    }

    // API-25: предел общий с входом
    [Fact]
    public async Task ForgotPassword_SixthRequestInMinute_Returns429()
    {
        // Arrange
        using var limited = factory.WithWebHostBuilder(b => b.UseSetting("RateLimits:LoginPerMinute", "5"));
        var client = limited.CreateClient();

        // Act
        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 6; i++)
            statuses.Add((await client.PostAsJsonAsync("/api/v1/auth/forgot-password", new { email = "a@homevision.test" })).StatusCode);

        // Assert
        Assert.All(statuses.Take(5), s => Assert.Equal(HttpStatusCode.OK, s));
        Assert.Equal(HttpStatusCode.TooManyRequests, statuses[5]);
    }

    private async Task<string> RegisterAsync()
    {
        var email = ApiFactory.CreateEmail();
        await factory.CreateUserClientAsync(email);
        return email;
    }

    private Task<HttpResponseMessage> ForgotAsync(string email) =>
        factory.CreateClient().PostAsJsonAsync("/api/v1/auth/forgot-password", new { email });

    private Task<HttpResponseMessage> ResetAsync(string userId, string token, string newPassword) =>
        factory.CreateClient().PostAsJsonAsync("/api/v1/auth/reset-password", new { userId, token, newPassword });

    private async Task<HttpStatusCode> LoginAsync(string email, string password) =>
        (await factory.CreateClient().PostAsJsonAsync("/api/v1/auth/login", new { email, password })).StatusCode;

    private async Task<List<EmailMessage>> GetEmailsAsync(string email)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().EmailMessages.Where(m => m.To == email).ToListAsync();
    }

    /// <summary>Достаёт ссылку из письма так же, как это сделает страница сайта.</summary>
    private async Task<(string UserId, string Token)> GetLinkAsync(string email)
    {
        var message = Assert.Single(await GetEmailsAsync(email));
        var link = new Uri(Regex.Match(message.Body, @"https?://\S+").Value);
        Assert.StartsWith($"{ApiFactory.AllowedOrigin}/reset-password?", link.ToString());
        var query = QueryHelpers.ParseQuery(link.Query);
        return (query["userId"].ToString(), query["token"].ToString());
    }

    private static async Task AssertInvalidLinkAsync(HttpResponseMessage response)
    {
        var body = await JsonAssert.GenericResponseAsync(response, HttpStatusCode.BadRequest);
        Assert.Equal("Ссылка недействительна или устарела. Запросите новую.", Assert.Single(body["errors"]!.AsArray())!.GetValue<string>());
    }
}
