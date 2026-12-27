using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json.Nodes;
using Microsoft.IdentityModel.JsonWebTokens;

namespace HomeVision.WebApi.Tests;

public class AdminControllerTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Users = "/api/v1/admin/users";

    // ПТ-19, API-04, API-24
    [Fact]
    public async Task GetUsers_WithoutTokenOrRole_Returns401And403WithBody()
    {
        // Arrange
        var guest = factory.CreateClient();
        var customer = await factory.CreateUserClientAsync();
        guest.DefaultRequestHeaders.Add("Origin", ApiFactory.AllowedOrigin);

        // Act
        var withoutToken = await guest.GetAsync(Users);
        var withCustomer = await customer.GetAsync(Users);

        // Assert
        var unauthorized = await JsonAssert.GenericResponseAsync(withoutToken, HttpStatusCode.Unauthorized);
        var forbidden = await JsonAssert.GenericResponseAsync(withCustomer, HttpStatusCode.Forbidden);
        Assert.NotEmpty(unauthorized["errors"]!.AsArray());
        Assert.NotEmpty(forbidden["errors"]!.AsArray());
        Assert.Equal(ApiFactory.AllowedOrigin, withoutToken.Headers.GetValues("Access-Control-Allow-Origin").Single());
        Assert.Equal("Bearer", withoutToken.Headers.WwwAuthenticate.Single().Scheme);
    }

    [Fact]
    public async Task GetUsers_Admin_ReturnsPageWithRoles()
    {
        // Arrange
        await factory.CreateUserClientAsync();
        var admin = await factory.LoginAsync(ApiFactory.AdminEmail);

        // Act
        var response = await admin.GetAsync(Users + "?pageSize=1");

        // Assert: первым создан администратор из настроек
        var body = await JsonAssert.GenericResponseAsync(response, HttpStatusCode.OK);
        var user = Assert.Single(body["data"]!.AsArray())!;
        Assert.Equal(ApiFactory.AdminEmail, user["email"]!.GetValue<string>());
        Assert.Equal("Admin", Assert.Single(user["roles"]!.AsArray())!.GetValue<string>());
        Assert.True(body["totalRecords"]!.GetValue<int>() >= 2);
        Assert.DoesNotContain("password", await response.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
    }

    // Б-10
    [Fact]
    public async Task SetRoles_CustomerToManagerAndAdmin_WorksAfterNextLogin()
    {
        // Arrange
        var admin = await factory.LoginAsync(ApiFactory.AdminEmail);
        var email = ApiFactory.CreateEmail();
        var oldToken = await factory.CreateUserClientAsync(email);
        var id = GetId(oldToken);

        // Act
        var response = await admin.PutAsJsonAsync($"{Users}/{id}/roles", new { roles = new[] { "Manager", "Admin" } });

        // Assert
        var data = (await JsonAssert.GenericResponseAsync(response, HttpStatusCode.OK))["data"]!;
        Assert.Equal(["Admin", "Manager"], data["roles"]!.AsArray().Select(r => r!.GetValue<string>()));
        Assert.Equal(HttpStatusCode.Forbidden, (await oldToken.GetAsync(Users)).StatusCode);
        var newToken = await factory.LoginAsync(email);
        Assert.Equal(HttpStatusCode.OK, (await newToken.GetAsync(Users)).StatusCode);

        // Второй администратор может снять роль с себя: первый остаётся
        var removed = await newToken.PutAsJsonAsync($"{Users}/{id}/roles", new { roles = new[] { "Customer" } });
        await JsonAssert.GenericResponseAsync(removed, HttpStatusCode.OK);
    }

    // Б-14
    [Fact]
    public async Task SetRoles_LastAdminRemovesOwnRole_ReturnsBadRequest()
    {
        // Arrange: свой экземпляр, чтобы другие тесты не добавили второго администратора
        using var own = new ApiFactory();
        var admin = await own.LoginAsync(ApiFactory.AdminEmail);
        var id = GetId(admin);

        // Act
        var response = await admin.PutAsJsonAsync($"{Users}/{id}/roles", new { roles = new[] { "Manager" } });

        // Assert
        await JsonAssert.GenericResponseAsync(response, HttpStatusCode.BadRequest);
        var me = await (await own.LoginAsync(ApiFactory.AdminEmail)).GetAsync("/api/v1/auth/me");
        Assert.Contains("Admin", (await me.Content.ReadAsStringAsync()));
    }

    [Theory]
    [InlineData("""{ "roles": ["Owner"] }""")]
    [InlineData("""{ "roles": [] }""")]
    [InlineData("{}")]
    public async Task SetRoles_InvalidRoles_ReturnsBadRequest(string json)
    {
        // Arrange
        var admin = await factory.LoginAsync(ApiFactory.AdminEmail);
        var id = GetId(await factory.CreateUserClientAsync());

        // Act
        var response = await admin.PutAsJsonAsync($"{Users}/{id}/roles", JsonNode.Parse(json));

        // Assert
        await JsonAssert.GenericResponseAsync(response, HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData("roles", """{ "roles": ["Customer"] }""")]
    [InlineData("verification", """{ "isVerified": true }""")]
    public async Task ChangeUser_UnknownId_ReturnsNotFound(string path, string json)
    {
        // Arrange
        var admin = await factory.LoginAsync(ApiFactory.AdminEmail);

        // Act
        var response = await admin.PutAsJsonAsync($"{Users}/{Guid.NewGuid()}/{path}", JsonNode.Parse(json));

        // Assert
        await JsonAssert.GenericResponseAsync(response, HttpStatusCode.NotFound);
    }

    // Б-12
    [Fact]
    public async Task SetVerification_TrueThenFalse_ChangesClaimInNextToken()
    {
        // Arrange
        var admin = await factory.LoginAsync(ApiFactory.AdminEmail);
        var email = ApiFactory.CreateEmail();
        var id = GetId(await factory.CreateUserClientAsync(email));

        // Act
        var verified = await SetAsync(true);
        var repeated = await SetAsync(true);
        var revoked = await SetAsync(false);

        // Assert
        Assert.Equal(("true", "true", "false"), (verified, repeated, revoked));

        async Task<string> SetAsync(bool isVerified)
        {
            var response = await admin.PutAsJsonAsync($"{Users}/{id}/verification", new { isVerified });
            var data = (await JsonAssert.GenericResponseAsync(response, HttpStatusCode.OK))["data"]!;
            Assert.Equal(isVerified, data["isVerified"]!.GetValue<bool>());
            var token = (await factory.LoginAsync(email)).DefaultRequestHeaders.Authorization!.Parameter;
            return new JsonWebToken(token).GetClaim("IsVerified").Value;
        }
    }

    private static string GetId(HttpClient client) =>
        new JsonWebToken(client.DefaultRequestHeaders.Authorization!.Parameter).GetClaim(ClaimTypes.NameIdentifier).Value;
}
