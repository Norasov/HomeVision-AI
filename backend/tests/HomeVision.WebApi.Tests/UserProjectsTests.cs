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

public class UserProjectsTests(ProjectApiFactory factory) : IClassFixture<ProjectApiFactory>
{
    private const string Projects = "/api/v1/projects";

    // ПТ-20
    [Theory]
    [InlineData("GET", "")]
    [InlineData("PUT", "")]
    [InlineData("DELETE", "")]
    [InlineData("GET", "/versions")]
    [InlineData("GET", "/versions/1")]
    [InlineData("POST", "/versions")]
    [InlineData("POST", "/claim")]
    public async Task AnyMethod_ForeignProject_ReturnsNotFound(string method, string path)
    {
        // Arrange
        var owner = await factory.CreateUserClientAsync();
        var stranger = await factory.CreateUserClientAsync();
        var (id, key) = await CreateProjectAsync(owner);
        object body = path == "/versions"
            ? new { runId = await GetRunIdAsync(), variantNumber = 1, revision = 1 }
            : new { title = "Чужое имя", revision = 1 };

        // Act
        var foreign = await SendAsync(stranger, method, $"/{id}{path}", body);
        var guest = await SendAsync(factory.CreateClient(), method, $"/{id}{path}", body);

        // Assert
        Assert.Null(key);    // владельцу ключ не нужен
        await JsonAssert.GenericResponseAsync(foreign, HttpStatusCode.NotFound);
        await JsonAssert.GenericResponseAsync(guest, path == "/claim" ? HttpStatusCode.Unauthorized : HttpStatusCode.NotFound);
        var own = await JsonAssert.GenericResponseAsync(await owner.GetAsync($"{Projects}/{id}"), HttpStatusCode.OK);
        Assert.Equal(1, own["data"]!["revision"]!.GetValue<int>());
    }

    // ПТ-21
    [Fact]
    public async Task Claim_GuestDraft_MovesToUserAndDisablesKey()
    {
        // Arrange
        var guest = factory.CreateClient();
        var user = await factory.CreateUserClientAsync();
        var (id, key) = await CreateProjectAsync(guest);

        // Act
        var claimed = await SendAsync(user, "POST", $"/{id}/claim", body: null, key);
        var byKey = await SendAsync(guest, "GET", $"/{id}", body: null, key);
        var repeated = await SendAsync(user, "POST", $"/{id}/claim", body: null, key);
        var byOther = await SendAsync(await factory.CreateUserClientAsync(), "POST", $"/{id}/claim", body: null, key);

        // Assert
        var data = (await JsonAssert.GenericResponseAsync(claimed, HttpStatusCode.OK))["data"]!;
        Assert.Equal(2, data["revision"]!.GetValue<int>());
        await JsonAssert.GenericResponseAsync(byKey, HttpStatusCode.NotFound);
        await JsonAssert.GenericResponseAsync(repeated, HttpStatusCode.NotFound);
        await JsonAssert.GenericResponseAsync(byOther, HttpStatusCode.NotFound);
        await JsonAssert.GenericResponseAsync(await user.GetAsync($"{Projects}/{id}"), HttpStatusCode.OK);
        var mine = await JsonAssert.GenericResponseAsync(await user.GetAsync(Projects), HttpStatusCode.OK);
        Assert.Equal(id, Assert.Single(mine["data"]!.AsArray())!["id"]!.GetValue<Guid>());
    }

    [Fact]
    public async Task Claim_WrongKey_ReturnsNotFound()
    {
        // Arrange
        var user = await factory.CreateUserClientAsync();
        var (id, _) = await CreateProjectAsync(factory.CreateClient());

        // Act
        var wrongKey = await SendAsync(user, "POST", $"/{id}/claim", body: null, "wrong");
        var withoutKey = await SendAsync(user, "POST", $"/{id}/claim", body: null);

        // Assert
        await JsonAssert.GenericResponseAsync(wrongKey, HttpStatusCode.NotFound);
        await JsonAssert.GenericResponseAsync(withoutKey, HttpStatusCode.NotFound);
    }

    // ПТ-22
    [Fact]
    public async Task GetMine_ThirdPageOf25_ReturnsLastFive()
    {
        // Arrange
        var user = await factory.CreateUserClientAsync();
        await AddProjectsAsync(user, Enumerable.Range(1, 25).Select(i => ($"Проект {i}", PlanMode.Apartment)));

        // Act
        var pages = new List<JsonNode>();
        for (var page = 1; page <= 3; page++)
        {
            var response = await user.GetAsync($"{Projects}?pageNumber={page}&pageSize=10");
            pages.Add(await JsonAssert.GenericResponseAsync(response, HttpStatusCode.OK));
        }

        // Assert
        var last = pages[2];
        Assert.Equal(5, last["data"]!.AsArray().Count);
        Assert.Equal((25, 3, 3, 10), (last["totalRecords"]!.GetValue<int>(), last["totalPages"]!.GetValue<int>(),
            last["pageNumber"]!.GetValue<int>(), last["pageSize"]!.GetValue<int>()));
        // API-16: страницы не пересекаются, последним идёт самый старый проект
        var titles = pages.SelectMany(p => p["data"]!.AsArray()).Select(p => p!["title"]!.GetValue<string>()).ToList();
        Assert.Equal(25, titles.Distinct().Count());
        Assert.Equal("Проект 1", titles[^1]);
        Assert.Null(last["data"]![0]!["plan"]);
    }

    [Theory]
    [InlineData("", 3)]
    [InlineData("?title=дом", 2)]
    [InlineData("?mode=house", 1)]
    [InlineData("?title=дом&mode=apartment", 1)]
    [InlineData("?title=нет", 0)]
    public async Task GetMine_WithFilter_ReturnsOnlyOwnMatching(string query, int expected)
    {
        // Arrange
        var user = await factory.CreateUserClientAsync();
        await AddProjectsAsync(user, [("Дом у реки", PlanMode.House), ("Мой ДОМ", PlanMode.Apartment), ("Студия", PlanMode.Apartment)]);
        await AddProjectsAsync(await factory.CreateUserClientAsync(), [("Чужой дом", PlanMode.House)]);

        // Act
        var response = await user.GetAsync(Projects + query);

        // Assert
        var body = await JsonAssert.GenericResponseAsync(response, HttpStatusCode.OK);
        Assert.Equal(expected, body["totalRecords"]!.GetValue<int>());
        Assert.Equal(expected, body["data"]!.AsArray().Count);
    }

    // API-17
    [Theory]
    [InlineData("?pageNumber=0", "pageNumber")]
    [InlineData("?pageSize=51", "pageSize")]
    [InlineData("?pageNumber=2147483647&pageSize=50", "pageNumber")]
    [InlineData("?mode=castle", "Mode")]
    public async Task GetMine_InvalidQuery_ReturnsBadRequest(string query, string expected)
    {
        // Arrange
        var user = await factory.CreateUserClientAsync();

        // Act
        var response = await user.GetAsync(Projects + query);

        // Assert
        var body = await JsonAssert.GenericResponseAsync(response, HttpStatusCode.BadRequest);
        Assert.Contains($"Поле {expected}", Assert.Single(body["errors"]!.AsArray())!.GetValue<string>());
    }

    [Fact]
    public async Task GetMine_Guest_ReturnsUnauthorized()
    {
        // Arrange, Act
        var response = await factory.CreateClient().GetAsync(Projects);

        // Assert
        await JsonAssert.GenericResponseAsync(response, HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task GetVersions_SecondPage_ReturnsOldestVersion()
    {
        // Arrange
        var user = await factory.CreateUserClientAsync();
        var (id, _) = await CreateProjectAsync(user);
        await SendAsync(user, "POST", $"/{id}/versions", new { runId = await GetRunIdAsync(), variantNumber = 2, revision = 1 });

        // Act
        var response = await user.GetAsync($"{Projects}/{id}/versions?pageNumber=2&pageSize=1");

        // Assert
        var body = await JsonAssert.GenericResponseAsync(response, HttpStatusCode.OK);
        Assert.Equal(1, Assert.Single(body["data"]!.AsArray())!["number"]!.GetValue<int>());
        Assert.Equal(2, body["totalRecords"]!.GetValue<int>());
    }

    // GET /runs/{id}: свой запуск виден только автору, и сохранить чужой в проект нельзя
    [Fact]
    public async Task Run_OfUser_IsVisibleOnlyToAuthor()
    {
        // Arrange
        var author = await factory.CreateUserClientAsync();
        var stranger = await factory.CreateUserClientAsync();
        var created = await author.PostAsJsonAsync("/api/v1/runs", new { mode = "apartment", apartment = new { totalAreaM2 = 65 } });
        var runId = (await JsonAssert.GenericResponseAsync(created, HttpStatusCode.OK))["data"]!["id"]!.GetValue<Guid>();
        var project = new { runId, variantNumber = 1, title = "Проект" };

        // Act
        var byAuthor = await author.GetAsync($"/api/v1/runs/{runId}");
        var byStranger = await stranger.GetAsync($"/api/v1/runs/{runId}");
        var byGuest = await factory.CreateClient().GetAsync($"/api/v1/runs/{runId}");
        var savedByStranger = await stranger.PostAsJsonAsync(Projects, project);
        var savedByAuthor = await author.PostAsJsonAsync(Projects, project);

        // Assert
        await JsonAssert.GenericResponseAsync(byAuthor, HttpStatusCode.OK);
        await JsonAssert.GenericResponseAsync(byStranger, HttpStatusCode.NotFound);
        await JsonAssert.GenericResponseAsync(byGuest, HttpStatusCode.NotFound);
        await JsonAssert.GenericResponseAsync(savedByStranger, HttpStatusCode.NotFound);
        await JsonAssert.GenericResponseAsync(savedByAuthor, HttpStatusCode.Created);
    }

    private async Task<(Guid Id, string? Key)> CreateProjectAsync(HttpClient client)
    {
        var response = await client.PostAsJsonAsync(
            Projects, new { runId = await GetRunIdAsync(), variantNumber = 1, title = "Моя квартира" });
        var data = (await JsonAssert.GenericResponseAsync(response, HttpStatusCode.Created))["data"]!;
        return (data["id"]!.GetValue<Guid>(), data["draftKey"]?.GetValue<string>());
    }

    private async Task<Guid> GetRunIdAsync() => (await factory.GetRunAsync())["id"]!.GetValue<Guid>();

    /// <summary>Записывает проекты сразу в базу: через API пришлось бы сохранять каждый по очереди.</summary>
    private async Task AddProjectsAsync(HttpClient owner, IEnumerable<(string Title, PlanMode Mode)> projects)
    {
        var token = new JsonWebToken(owner.DefaultRequestHeaders.Authorization!.Parameter);
        var ownerId = token.GetClaim(ClaimTypes.NameIdentifier).Value;
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        context.Projects.AddRange(projects.Select((p, i) => new Project
        {
            OwnerId = ownerId,
            Title = p.Title,
            Mode = p.Mode,
            UpdatedAt = DateTime.UtcNow.AddMinutes(i)
        }));
        await context.SaveChangesAsync();
    }

    private static Task<HttpResponseMessage> SendAsync(
        HttpClient client, string method, string path, object? body, string? key = null)
    {
        var request = new HttpRequestMessage(new HttpMethod(method), Projects + path);
        if (key is not null)
            request.Headers.Add("X-Draft-Key", key);
        if (body is not null && method != "GET")
            request.Content = JsonContent.Create(body);
        return client.SendAsync(request);
    }
}
