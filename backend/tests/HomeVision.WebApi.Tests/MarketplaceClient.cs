using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json.Nodes;
using HomeVision.Domain.Entities;
using HomeVision.Domain.Planning;
using HomeVision.Infrastructure.Data;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;

namespace HomeVision.WebApi.Tests;

/// <summary>Общие шаги тестов маркетплейса.</summary>
internal static class MarketplaceClient
{
    public const string Listings = "/api/v1/listings";

    public static string GetUserId(this HttpClient client) =>
        new JsonWebToken(client.DefaultRequestHeaders.Authorization!.Parameter).GetClaim(ClaimTypes.NameIdentifier).Value;

    public static async Task<HttpClient> CreateVerifiedAuthorAsync(this ApiFactory factory)
    {
        var email = ApiFactory.CreateEmail();
        var id = (await factory.CreateUserClientAsync(email)).GetUserId();
        var admin = await factory.LoginAsync(ApiFactory.AdminEmail);
        await JsonAssert.GenericResponseAsync(
            await admin.PutAsJsonAsync($"/api/v1/admin/users/{id}/verification", new { isVerified = true }), HttpStatusCode.OK);
        return await factory.LoginAsync(email);    // подтверждение записано в токене, нужен новый вход
    }

    public static async Task<HttpClient> CreateManagerAsync(this ApiFactory factory)
    {
        var email = ApiFactory.CreateEmail();
        var id = (await factory.CreateUserClientAsync(email)).GetUserId();
        var admin = await factory.LoginAsync(ApiFactory.AdminEmail);
        await JsonAssert.GenericResponseAsync(
            await admin.PutAsJsonAsync($"/api/v1/admin/users/{id}/roles", new { roles = new[] { "Manager" } }), HttpStatusCode.OK);
        return await factory.LoginAsync(email);
    }

    public static async Task<Guid> CreateProjectAsync(this ProjectApiFactory factory, HttpClient client)
    {
        var runId = (await factory.GetRunAsync())["id"]!.GetValue<Guid>();
        var response = await client.PostAsJsonAsync("/api/v1/projects", new { title = "Проект", runId, variantNumber = 1 });
        return GetId(await JsonAssert.GenericResponseAsync(response, HttpStatusCode.Created));
    }

    public static async Task<Guid> CreateHouseProjectAsync(this ProjectApiFactory factory, HttpClient client, JsonNode? appearance)
    {
        var runId = (await factory.GetHouseRunAsync())["id"]!.GetValue<Guid>();
        var response = await client.PostAsJsonAsync("/api/v1/projects", new { title = "Дом", runId, variantNumber = 1, appearance });
        return GetId(await JsonAssert.GenericResponseAsync(response, HttpStatusCode.Created));
    }

    public static async Task<Guid> PublishAsync(this ProjectApiFactory factory, HttpClient client, string title = "Публикация", params string[] tags)
    {
        var projectId = await factory.CreateProjectAsync(client);
        var response = await client.PostAsJsonAsync(
            Listings, new { projectId, versionNumber = 1, title, description = "Описание", terms = "Условия", tags });
        return GetId(await JsonAssert.GenericResponseAsync(response, HttpStatusCode.Created));
    }

    public static async Task<Guid> PublishPaidAsync(this ProjectApiFactory factory, HttpClient verifiedAuthor)
    {
        var id = await factory.PublishAsync(verifiedAuthor);
        var response = await verifiedAuthor.PutAsJsonAsync($"{Listings}/{id}/price", new { price = 100, currency = "USD" });
        await JsonAssert.GenericResponseAsync(response, HttpStatusCode.OK);
        return id;
    }

    /// <summary>Публикации сразу в базе: для поиска нужны разные дома, а генерировать их долго.</summary>
    public static async Task AddListingsAsync(this ApiFactory factory, params Listing[] listings)
    {
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        context.AddRange(listings.AsEnumerable());
        await context.SaveChangesAsync();
    }

    public static Listing CreateHouse(string authorId, Tag tag, decimal areaM2 = 150, bool hasGarage = true, int minute = 0) => new()
    {
        AuthorId = authorId,
        Title = $"Дом {minute}",
        Plan = ControlApartment.Create(),
        Mode = PlanMode.House,
        TotalAreaM2 = areaM2,
        WidthMm = 12_000,
        LengthMm = 9_000,
        Floors = 1,
        Bedrooms = 3,
        HasGarage = hasGarage,
        CreatedAt = DateTime.UtcNow.AddMinutes(minute),
        Tags = [tag]
    };

    public static Guid GetId(JsonNode body) => body["data"]!["id"]!.GetValue<Guid>();
}
