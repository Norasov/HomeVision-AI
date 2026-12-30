using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using HomeVision.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HomeVision.WebApi.Tests;

public class ProjectsControllerTests(ProjectApiFactory factory) : IClassFixture<ProjectApiFactory>
{
    private const string UnknownKey = "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA";

    // ПТ-14
    [Fact]
    public async Task GetById_GuestProject_OpensOnlyWithItsKey()
    {
        // Arrange
        var (id, key) = await CreateProjectAsync();
        var (_, otherKey) = await CreateProjectAsync();

        // Act
        var withKey = await SendAsync(HttpMethod.Get, $"/{id}", key);
        var withoutKey = await SendAsync(HttpMethod.Get, $"/{id}", key: null);
        var withOtherKey = await SendAsync(HttpMethod.Get, $"/{id}", otherKey);

        // Assert
        var data = (await JsonAssert.GenericResponseAsync(withKey, HttpStatusCode.OK))["data"]!;
        Assert.Equal("Моя квартира", data["title"]!.GetValue<string>());
        Assert.Equal("apartment", data["mode"]!.GetValue<string>());
        Assert.Equal((1, 1), (data["currentVersionNumber"]!.GetValue<int>(), data["revision"]!.GetValue<int>()));
        Assert.Equal((await GetVariantPlanAsync(1)).ToJsonString(), data["plan"]!.ToJsonString());
        await JsonAssert.GenericResponseAsync(withoutKey, HttpStatusCode.NotFound);
        await JsonAssert.GenericResponseAsync(withOtherKey, HttpStatusCode.NotFound);
    }

    // Б-15, Ж-03
    [Fact]
    public async Task Create_Guest_StoresOnlyKeyHash()
    {
        // Arrange, Act
        var (id, key) = await CreateProjectAsync();

        // Assert: 32 байта в Base64Url — это 43 символа
        Assert.Matches("^[A-Za-z0-9_-]{43}$", key);
        using var scope = factory.Services.CreateScope();
        var project = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Projects.SingleAsync(p => p.Id == id);
        Assert.Matches("^[0-9A-F]{64}$", project.DraftKeyHash);
        Assert.DoesNotContain(factory.Logs.Entries, e => e.Message.Contains(key));
        var opened = await SendAsync(HttpMethod.Get, $"/{id}", key);
        Assert.DoesNotContain("draftKey", await opened.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData(true, 9, HttpStatusCode.BadRequest)]
    [InlineData(true, 0, HttpStatusCode.BadRequest)]
    [InlineData(false, 1, HttpStatusCode.NotFound)]
    public async Task Create_UnknownVariant_IsRejected(bool isKnownRun, int variantNumber, HttpStatusCode expected)
    {
        // Arrange
        var runId = isKnownRun ? await GetRunIdAsync() : Guid.NewGuid();

        // Act
        var response = await SendAsync(HttpMethod.Post, "", key: null, new { runId, variantNumber, title = "Проект" });

        // Assert
        await JsonAssert.GenericResponseAsync(response, expected);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task Create_WithoutTitle_ReturnsBadRequest(string? title)
    {
        // Arrange
        var runId = await GetRunIdAsync();

        // Act
        var response = await SendAsync(HttpMethod.Post, "", key: null, new { runId, variantNumber = 1, title });

        // Assert
        await JsonAssert.GenericResponseAsync(response, HttpStatusCode.BadRequest);
    }

    // ПТ-15
    [Fact]
    public async Task AddVersion_SameRevisionTwice_SecondReturnsConflict()
    {
        // Arrange
        var (id, key) = await CreateProjectAsync();
        var version = new { runId = await GetRunIdAsync(), variantNumber = 2, revision = 1 };

        // Act
        var first = await SendAsync(HttpMethod.Post, $"/{id}/versions", key, version);
        var second = await SendAsync(HttpMethod.Post, $"/{id}/versions", key, version);

        // Assert
        var data = (await JsonAssert.GenericResponseAsync(first, HttpStatusCode.Created))["data"]!;
        Assert.Equal((2, 2), (data["currentVersionNumber"]!.GetValue<int>(), data["revision"]!.GetValue<int>()));
        Assert.Equal((await GetVariantPlanAsync(2)).ToJsonString(), data["plan"]!.ToJsonString());
        await JsonAssert.GenericResponseAsync(second, HttpStatusCode.Conflict);
        var versions = await SendAsync(HttpMethod.Get, $"/{id}/versions", key);
        var numbers = (await JsonAssert.GenericResponseAsync(versions, HttpStatusCode.OK))["data"]!.AsArray();
        Assert.Equal([2, 1], numbers.Select(v => v!["number"]!.GetValue<int>()));
    }

    [Fact]
    public async Task Update_Title_RequiresCurrentRevision()
    {
        // Arrange
        var (id, key) = await CreateProjectAsync();

        // Act
        var updated = await SendAsync(HttpMethod.Put, $"/{id}", key, new { title = "Новое имя", revision = 1 });
        var stale = await SendAsync(HttpMethod.Put, $"/{id}", key, new { title = "Старая вкладка", revision = 1 });

        // Assert
        var data = (await JsonAssert.GenericResponseAsync(updated, HttpStatusCode.OK))["data"]!;
        Assert.Equal(("Новое имя", 2), (data["title"]!.GetValue<string>(), data["revision"]!.GetValue<int>()));
        await JsonAssert.GenericResponseAsync(stale, HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task GetVersion_OldNumber_ReturnsItsPlan()
    {
        // Arrange
        var (id, key) = await CreateProjectAsync();
        await SendAsync(HttpMethod.Post, $"/{id}/versions", key,
            new { runId = await GetRunIdAsync(), variantNumber = 2, revision = 1 });

        // Act
        var old = await SendAsync(HttpMethod.Get, $"/{id}/versions/1", key);
        var unknown = await SendAsync(HttpMethod.Get, $"/{id}/versions/3", key);

        // Assert
        var data = (await JsonAssert.GenericResponseAsync(old, HttpStatusCode.OK))["data"]!;
        Assert.Equal((await GetVariantPlanAsync(1)).ToJsonString(), data["plan"]!.ToJsonString());
        await JsonAssert.GenericResponseAsync(unknown, HttpStatusCode.NotFound);
    }

    // ПТ-16
    [Fact]
    public async Task GetById_RunDeleted_ReturnsSamePlan()
    {
        // Arrange: отдельное приложение, чтобы не удалить запуск у других тестов
        using var ownFactory = new ProjectApiFactory();
        var tests = new ProjectsControllerTests(ownFactory);
        var (id, key) = await tests.CreateProjectAsync();
        var expected = await tests.GetVariantPlanAsync(1);
        using (var scope = ownFactory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            context.GenerationRuns.RemoveRange(await context.GenerationRuns.ToListAsync());
            await context.SaveChangesAsync();
        }

        // Act
        var response = await tests.SendAsync(HttpMethod.Get, $"/{id}", key);

        // Assert
        var body = await JsonAssert.GenericResponseAsync(response, HttpStatusCode.OK);
        Assert.Equal(expected.ToJsonString(), body["data"]!["plan"]!.ToJsonString());
    }

    [Fact]
    public async Task Delete_WithKey_RemovesProject()
    {
        // Arrange
        var (id, key) = await CreateProjectAsync();

        // Act
        var deleted = await SendAsync(HttpMethod.Delete, $"/{id}", key);

        // Assert
        await JsonAssert.GenericResponseAsync(deleted, HttpStatusCode.OK);
        await JsonAssert.GenericResponseAsync(await SendAsync(HttpMethod.Get, $"/{id}", key), HttpStatusCode.NotFound);
    }

    // Каждый метод проекта закрыт ключом
    [Theory]
    [InlineData("PUT", "")]
    [InlineData("DELETE", "")]
    [InlineData("GET", "/versions")]
    [InlineData("GET", "/versions/1")]
    [InlineData("POST", "/versions")]
    [InlineData("POST", "/appearance-versions")]
    public async Task AnyMethod_WrongKey_ReturnsNotFound(string method, string path)
    {
        // Arrange
        var (id, key) = await CreateProjectAsync();
        object? body = method switch
        {
            "PUT" => new { title = "Чужое имя", revision = 1 },
            "POST" when path == "/appearance-versions" => new { sourceVersionNumber = 1, revision = 1, appearance = (object?)null },
            "POST" => new { runId = await GetRunIdAsync(), variantNumber = 1, revision = 1 },
            _ => null
        };

        // Act
        var response = await SendAsync(new HttpMethod(method), $"/{id}{path}", UnknownKey, body);

        // Assert
        await JsonAssert.GenericResponseAsync(response, HttpStatusCode.NotFound);
        var project = await JsonAssert.GenericResponseAsync(await SendAsync(HttpMethod.Get, $"/{id}", key), HttpStatusCode.OK);
        Assert.Equal(1, project["data"]!["revision"]!.GetValue<int>());
    }

    private async Task<(Guid Id, string Key)> CreateProjectAsync()
    {
        var response = await SendAsync(
            HttpMethod.Post, "", key: null, new { runId = await GetRunIdAsync(), variantNumber = 1, title = " Моя квартира " });
        var data = (await JsonAssert.GenericResponseAsync(response, HttpStatusCode.Created))["data"]!;
        return (data["id"]!.GetValue<Guid>(), data["draftKey"]!.GetValue<string>());
    }

    private async Task<Guid> GetRunIdAsync() => (await factory.GetRunAsync())["id"]!.GetValue<Guid>();

    private async Task<JsonNode> GetVariantPlanAsync(int number) =>
        (await factory.GetRunAsync())["variants"]![number - 1]!["plan"]!;

    private Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, string? key, object? body = null)
    {
        var request = new HttpRequestMessage(method, "/api/v1/projects" + path);
        if (key is not null)
            request.Headers.Add("X-Draft-Key", key);
        if (body is not null)
            request.Content = JsonContent.Create(body);
        return factory.CreateClient().SendAsync(request);
    }
}
