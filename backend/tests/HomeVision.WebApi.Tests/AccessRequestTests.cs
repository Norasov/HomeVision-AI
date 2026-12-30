using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using HomeVision.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static HomeVision.WebApi.Tests.MarketplaceClient;

namespace HomeVision.WebApi.Tests;

public class AccessRequestTests(ProjectApiFactory factory) : IClassFixture<ProjectApiFactory>
{
    private const string Projects = "/api/v1/projects";

    // ПТ-35
    [Fact]
    public async Task Copy_PaidListing_WorksOnlyAfterApproval()
    {
        // Arrange
        var author = await factory.CreateVerifiedAuthorAsync();
        var buyer = await factory.CreateUserClientAsync();
        var id = await factory.PublishPaidAsync(author);
        var before = await GetListingAsync(id);

        // Act
        var withoutRequest = await CopyAsync(buyer, id);
        await JsonAssert.GenericResponseAsync(await RequestAsync(buyer, id), HttpStatusCode.Created);
        var pending = await CopyAsync(buyer, id);
        await JsonAssert.GenericResponseAsync(await DecideAsync(author, id, buyer, isApproved: false), HttpStatusCode.OK);
        var rejected = await CopyAsync(buyer, id);
        var decided = await JsonAssert.GenericResponseAsync(await DecideAsync(author, id, buyer, isApproved: true), HttpStatusCode.OK);
        var approved = await CopyAsync(buyer, id);

        // Assert
        await JsonAssert.GenericResponseAsync(withoutRequest, HttpStatusCode.Forbidden);
        await JsonAssert.GenericResponseAsync(pending, HttpStatusCode.Forbidden);
        await JsonAssert.GenericResponseAsync(rejected, HttpStatusCode.Forbidden);
        Assert.Equal("approved", decided["data"]!["status"]!.GetValue<string>());
        Assert.NotNull(decided["data"]!["decidedAt"]);
        var copyId = GetId(await JsonAssert.GenericResponseAsync(approved, HttpStatusCode.Created));

        // Правка копии не меняет оригинал
        var runId = (await factory.GetRunAsync())["id"]!.GetValue<Guid>();
        var edited = await buyer.PostAsJsonAsync($"{Projects}/{copyId}/versions", new { runId, variantNumber = 2, revision = 1 });
        await JsonAssert.GenericResponseAsync(edited, HttpStatusCode.Created);
        var renamed = await buyer.PutAsJsonAsync($"{Projects}/{copyId}", new { title = "Моя копия", revision = 2 });
        var copy = (await JsonAssert.GenericResponseAsync(renamed, HttpStatusCode.OK))["data"]!;
        var after = await GetListingAsync(id);
        Assert.Equal(before.ToJsonString(), after.ToJsonString());
        Assert.NotEqual(after["plan"]!.ToJsonString(), copy["plan"]!.ToJsonString());
        var first = await JsonAssert.GenericResponseAsync(await buyer.GetAsync($"{Projects}/{copyId}/versions/1"), HttpStatusCode.OK);
        Assert.Equal(before["plan"]!.ToJsonString(), first["data"]!["plan"]!.ToJsonString());
    }

    [Fact]
    public async Task Copy_FreeOrOwnListing_NeedsNoRequest()
    {
        // Arrange
        var author = await factory.CreateVerifiedAuthorAsync();
        var paidId = await factory.PublishPaidAsync(author);
        var freeId = await factory.PublishAsync(author);

        // Act
        var free = await CopyAsync(await factory.CreateUserClientAsync(), freeId);
        var own = await CopyAsync(author, paidId);
        var guest = await CopyAsync(factory.CreateClient(), freeId);

        // Assert
        await JsonAssert.GenericResponseAsync(free, HttpStatusCode.Created);
        await JsonAssert.GenericResponseAsync(own, HttpStatusCode.Created);
        await JsonAssert.GenericResponseAsync(guest, HttpStatusCode.Unauthorized);
    }

    // Согласовано с автором: скопированную версию публиковать нельзя, свою новую — можно
    [Fact]
    public async Task Publish_CopiedProject_AllowsOnlyOwnVersions()
    {
        // Arrange
        var user = await factory.CreateUserClientAsync();
        var id = await factory.PublishAsync(await factory.CreateUserClientAsync());
        var copyId = GetId(await JsonAssert.GenericResponseAsync(await CopyAsync(user, id), HttpStatusCode.Created));
        var runId = (await factory.GetRunAsync())["id"]!.GetValue<Guid>();
        await user.PostAsJsonAsync($"{Projects}/{copyId}/versions", new { runId, variantNumber = 2, revision = 1 });

        // Act
        var copied = await user.PostAsJsonAsync(Listings, new { projectId = copyId, versionNumber = 1, title = "Чужое" });
        var own = await user.PostAsJsonAsync(Listings, new { projectId = copyId, versionNumber = 2, title = "Своё" });

        // Assert
        await JsonAssert.GenericResponseAsync(copied, HttpStatusCode.BadRequest);
        await JsonAssert.GenericResponseAsync(own, HttpStatusCode.Created);
    }

    [Fact]
    public async Task Request_NotAllowed_ReturnsReason()
    {
        // Arrange
        var author = await factory.CreateVerifiedAuthorAsync();
        var buyer = await factory.CreateUserClientAsync();
        var paidId = await factory.PublishPaidAsync(author);
        var freeId = await factory.PublishAsync(author);
        await RequestAsync(buyer, paidId);

        // Act, Assert
        await JsonAssert.GenericResponseAsync(await RequestAsync(buyer, paidId), HttpStatusCode.Conflict);
        await JsonAssert.GenericResponseAsync(await RequestAsync(buyer, freeId), HttpStatusCode.BadRequest);
        await JsonAssert.GenericResponseAsync(await RequestAsync(author, paidId), HttpStatusCode.BadRequest);
        await JsonAssert.GenericResponseAsync(await RequestAsync(buyer, Guid.NewGuid()), HttpStatusCode.NotFound);
        await JsonAssert.GenericResponseAsync(await RequestAsync(factory.CreateClient(), paidId), HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task GetRequests_IncomingAndOutgoing_ShowOnlyOwn()
    {
        // Arrange
        var author = await factory.CreateVerifiedAuthorAsync();
        var buyer = await factory.CreateUserClientAsync();
        var id = await factory.PublishPaidAsync(author);
        await RequestAsync(buyer, id);

        // Act
        var incoming = Assert.Single(await GetRequestsAsync(author, "incoming"))!;
        var outgoing = Assert.Single(await GetRequestsAsync(buyer, "outgoing"))!;

        // Assert
        Assert.Equal((id, "Публикация", buyer.GetUserId(), "Тестовый пользователь", "pending", "Хочу дом"), (
            incoming["listingId"]!.GetValue<Guid>(), incoming["listingTitle"]!.GetValue<string>(), incoming["buyerId"]!.GetValue<string>(),
            incoming["buyerName"]!.GetValue<string>(), incoming["status"]!.GetValue<string>(), incoming["message"]!.GetValue<string>()));
        Assert.DoesNotContain("@", incoming.ToJsonString());
        Assert.Equal(incoming.ToJsonString(), outgoing.ToJsonString());
        Assert.Empty(await GetRequestsAsync(author, "outgoing"));
        Assert.Empty(await GetRequestsAsync(buyer, "incoming"));
        await JsonAssert.GenericResponseAsync(await factory.CreateClient().GetAsync("/api/v1/requests/incoming"), HttpStatusCode.Unauthorized);
    }

    // Б-13
    [Fact]
    public async Task Decide_NotAuthor_ReturnsNotFound()
    {
        // Arrange
        var author = await factory.CreateVerifiedAuthorAsync();
        var buyer = await factory.CreateUserClientAsync();
        var id = await factory.PublishPaidAsync(author);
        await RequestAsync(buyer, id);

        // Act
        var byBuyer = await DecideAsync(buyer, id, buyer, isApproved: true);
        var byAdmin = await DecideAsync(await factory.LoginAsync(ApiFactory.AdminEmail), id, buyer, isApproved: true);
        var unknownBuyer = await DecideAsync(author, id, author, isApproved: true);
        var empty = await author.PutAsJsonAsync($"{Listings}/{id}/requests/{buyer.GetUserId()}", new { });

        // Assert
        await JsonAssert.GenericResponseAsync(byBuyer, HttpStatusCode.NotFound);
        await JsonAssert.GenericResponseAsync(byAdmin, HttpStatusCode.NotFound);
        await JsonAssert.GenericResponseAsync(unknownBuyer, HttpStatusCode.NotFound);
        await JsonAssert.GenericResponseAsync(empty, HttpStatusCode.BadRequest);
        await JsonAssert.GenericResponseAsync(await CopyAsync(buyer, id), HttpStatusCode.Forbidden);
    }

    // ПТ-78
    [Fact]
    public async Task Copy_PaidHouse_KeepsLookAndHasNoBrief()
    {
        // Arrange
        var author = await factory.CreateVerifiedAuthorAsync();
        var buyer = await factory.CreateUserClientAsync();
        var projectId = await factory.CreateHouseProjectAsync(author, TestAppearance.Brick());
        var published = await author.PostAsJsonAsync(Listings, new { projectId, versionNumber = 1, title = "Дом" });
        var id = MarketplaceClient.GetId(await JsonAssert.GenericResponseAsync(published, HttpStatusCode.Created));
        var priced = await author.PutAsJsonAsync($"{Listings}/{id}/price", new { price = 100, currency = "USD" });
        await JsonAssert.GenericResponseAsync(priced, HttpStatusCode.OK);
        await RequestAsync(buyer, id);
        var early = await CopyAsync(buyer, id);
        await DecideAsync(author, id, buyer, isApproved: true);

        // Act
        var copied = await CopyAsync(buyer, id);

        // Assert
        await JsonAssert.GenericResponseAsync(early, HttpStatusCode.Forbidden);
        var copyId = MarketplaceClient.GetId(await JsonAssert.GenericResponseAsync(copied, HttpStatusCode.Created));
        var response = await buyer.GetAsync($"/api/v1/projects/{copyId}");
        var copy = (await JsonAssert.GenericResponseAsync(response, HttpStatusCode.OK))["data"]!;
        Assert.Equal((await GetListingAsync(id))["plan"]!.ToJsonString(), copy["plan"]!.ToJsonString());
        Assert.True(JsonNode.DeepEquals(TestAppearance.Brick(), copy["appearance"]), copy["appearance"]?.ToJsonString());
        using var scope = factory.Services.CreateScope();
        var version = await scope.ServiceProvider.GetRequiredService<AppDbContext>().ProjectVersions.SingleAsync(v => v.ProjectId == copyId);
        Assert.Null(version.Brief);
    }

    private async Task<JsonNode> GetListingAsync(Guid id) =>
        (await JsonAssert.GenericResponseAsync(await factory.CreateClient().GetAsync($"{Listings}/{id}"), HttpStatusCode.OK))["data"]!;

    private static async Task<JsonArray> GetRequestsAsync(HttpClient client, string direction) =>
        (await JsonAssert.GenericResponseAsync(await client.GetAsync($"/api/v1/requests/{direction}"), HttpStatusCode.OK))["data"]!.AsArray();

    private static Task<HttpResponseMessage> CopyAsync(HttpClient client, Guid id) => client.PostAsync($"{Listings}/{id}/copy", null);

    private static Task<HttpResponseMessage> RequestAsync(HttpClient client, Guid id) =>
        client.PostAsJsonAsync($"{Listings}/{id}/requests", new { message = "Хочу дом" });

    private static Task<HttpResponseMessage> DecideAsync(HttpClient client, Guid id, HttpClient buyer, bool isApproved) =>
        client.PutAsJsonAsync($"{Listings}/{id}/requests/{buyer.GetUserId()}", new { isApproved });
}
