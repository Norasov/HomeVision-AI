using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using HomeVision.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HomeVision.WebApi.Tests;

/// <summary>Оформление дома в проекте и его версиях (раздел 6 ТЗ на архитектуру).</summary>
public class AppearanceVersionTests(ProjectApiFactory factory) : IClassFixture<ProjectApiFactory>
{
    private const string Projects = "/api/v1/projects";

    // Старый клиент ничего не знает про оформление
    [Fact]
    public async Task Create_WithoutAppearance_ReturnsNull()
    {
        // Arrange
        var (client, id) = await CreateProjectAsync(appearance: null);

        // Act
        var project = await GetAsync(client, $"/{id}");
        var version = await GetAsync(client, $"/{id}/versions/1");

        // Assert
        Assert.True(project.AsObject().TryGetPropertyValue("appearance", out var current));
        Assert.True(version.AsObject().TryGetPropertyValue("appearance", out var first));
        Assert.Null(current);
        Assert.Null(first);
    }

    [Fact]
    public async Task Create_HouseWithAppearance_ReturnsSameChoice()
    {
        // Arrange, Act
        var (client, id) = await CreateProjectAsync(TestAppearance.Brick());

        // Assert: ручные уклон и свес вернулись такими же
        AssertSame(TestAppearance.Brick(), (await GetAsync(client, $"/{id}"))["appearance"]);
        AssertSame(TestAppearance.Brick(), (await GetAsync(client, $"/{id}/versions/1"))["appearance"]);
        var item = Assert.Single((await GetAsync(client, $"/{id}/versions")).AsArray())!;
        Assert.Equal(("brick", "red"), (item["styleId"]!.GetValue<string>(), item["variantId"]!.GetValue<string>()));
    }

    [Fact]
    public async Task AddVersion_WithAppearance_SavesItWithNewPlan()
    {
        // Arrange
        var (client, id) = await CreateProjectAsync(TestAppearance.Modern());
        var runId = (await factory.GetHouseRunAsync())["id"]!.GetValue<Guid>();

        // Act
        var response = await client.PostAsJsonAsync(
            $"{Projects}/{id}/versions", new { runId, variantNumber = 1, revision = 1, appearance = TestAppearance.Brick() });

        // Assert
        var data = (await JsonAssert.GenericResponseAsync(response, HttpStatusCode.Created))["data"]!;
        AssertSame(TestAppearance.Brick(), data["appearance"]);
        AssertSame(TestAppearance.Modern(), (await GetAsync(client, $"/{id}/versions/1"))["appearance"]);
    }

    [Fact]
    public async Task AddAppearanceVersion_ChangeThenReset_KeepsPlanAndHistory()
    {
        // Arrange
        var (client, id) = await CreateProjectAsync(TestAppearance.Modern());
        var plan = (await GetAsync(client, $"/{id}"))["plan"]!.ToJsonString();

        // Act
        var changed = await PostAsync(client, id, sourceVersionNumber: 1, revision: 1, TestAppearance.Brick());
        var reset = await PostAsync(client, id, sourceVersionNumber: 2, revision: 2, appearance: null);
        var fromFirst = await PostAsync(client, id, sourceVersionNumber: 1, revision: 3, TestAppearance.Modern("overhangMm", 100));

        // Assert
        var second = (await JsonAssert.GenericResponseAsync(changed, HttpStatusCode.Created))["data"]!;
        Assert.Equal((2, 2), (second["currentVersionNumber"]!.GetValue<int>(), second["revision"]!.GetValue<int>()));
        AssertSame(TestAppearance.Brick(), second["appearance"]);
        Assert.Null((await JsonAssert.GenericResponseAsync(reset, HttpStatusCode.Created))["data"]!["appearance"]);
        var fourth = (await JsonAssert.GenericResponseAsync(fromFirst, HttpStatusCode.Created))["data"]!;
        Assert.Equal(4, fourth["currentVersionNumber"]!.GetValue<int>());
        Assert.Equal(plan, fourth["plan"]!.ToJsonString());
        AssertSame(TestAppearance.Modern(), (await GetAsync(client, $"/{id}/versions/1"))["appearance"]);
        AssertSame(TestAppearance.Brick(), (await GetAsync(client, $"/{id}/versions/2"))["appearance"]);
    }

    // ПТ-72
    [Fact]
    public async Task Claim_GuestProjectWithHistory_KeepsAppearance()
    {
        // Arrange
        var (guest, id) = await CreateProjectAsync(TestAppearance.Modern());
        await JsonAssert.GenericResponseAsync(await PostAsync(guest, id, 1, 1, TestAppearance.Brick()), HttpStatusCode.Created);
        var key = guest.DefaultRequestHeaders.GetValues("X-Draft-Key").Single();
        var user = await factory.CreateUserClientAsync();
        var claim = new HttpRequestMessage(HttpMethod.Post, $"{Projects}/{id}/claim") { Headers = { { "X-Draft-Key", key } } };

        // Act
        var response = await user.SendAsync(claim);

        // Assert
        var data = (await JsonAssert.GenericResponseAsync(response, HttpStatusCode.OK))["data"]!;
        AssertSame(TestAppearance.Brick(), data["appearance"]);
        AssertSame(TestAppearance.Modern(), (await GetAsync(user, $"/{id}/versions/1"))["appearance"]);
        await JsonAssert.GenericResponseAsync(await PostAsync(user, id, 1, revision: 2, null), HttpStatusCode.Conflict);
        await JsonAssert.GenericResponseAsync(await PostAsync(user, id, 1, revision: 3, null), HttpStatusCode.Created);
        await JsonAssert.GenericResponseAsync(await PostAsync(guest, id, 1, revision: 4, null), HttpStatusCode.NotFound);
        Assert.DoesNotContain(factory.Logs.Entries, e => e.Message.Contains(key));
    }

    // ПТ-73
    [Fact]
    public async Task AddAppearanceVersion_RunDeleted_NeedsNoGeneration()
    {
        // Arrange: отдельное приложение, чтобы не удалить запуск у других тестов
        using var ownFactory = new ProjectApiFactory();
        var tests = new AppearanceVersionTests(ownFactory);
        var (client, id) = await tests.CreateProjectAsync(TestAppearance.Modern());
        var plan = (await GetAsync(client, $"/{id}"))["plan"]!.ToJsonString();
        using (var scope = ownFactory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            context.GenerationRuns.RemoveRange(await context.GenerationRuns.ToListAsync());
            foreach (var version in await context.ProjectVersions.ToListAsync())
                version.RunId = null;    // в PostgreSQL это делает внешний ключ
            await context.SaveChangesAsync();
        }

        // Act
        var response = await PostAsync(client, id, 1, 1, TestAppearance.Brick());

        // Assert
        var data = (await JsonAssert.GenericResponseAsync(response, HttpStatusCode.Created))["data"]!;
        Assert.Equal(plan, data["plan"]!.ToJsonString());
        AssertSame(TestAppearance.Modern(), (await GetAsync(client, $"/{id}/versions/1"))["appearance"]);
    }

    // ПТ-74
    [Fact]
    public async Task AddAppearanceVersion_SameRevisionTwice_SecondReturnsConflict()
    {
        // Arrange
        var (client, id) = await CreateProjectAsync(TestAppearance.Modern());

        // Act
        var first = await PostAsync(client, id, 1, 1, TestAppearance.Brick());
        var second = await PostAsync(client, id, 1, 1, null);

        // Assert
        await JsonAssert.GenericResponseAsync(first, HttpStatusCode.Created);
        await JsonAssert.GenericResponseAsync(second, HttpStatusCode.Conflict);
        Assert.Equal(2, (await GetAsync(client, $"/{id}/versions")).AsArray().Count);
    }

    // ПТ-75
    [Theory]
    [InlineData("styleId", "\"castle\"")]
    [InlineData("variantId", "\"red\"")]
    [InlineData("risePer1000", "650")]
    [InlineData("overhangMm", "-1")]
    [InlineData("appearanceSeed", "-1")]
    [InlineData("wallMaterialId", "\"https://example.com/brick.png\"")]
    [InlineData("frameId", "null")]
    [InlineData("catalogVersion", "2")]
    public async Task AnyWrite_InvalidAppearance_ReturnsFieldAndChangesNothing(string field, string value)
    {
        // Arrange
        var (client, id) = await CreateProjectAsync(TestAppearance.Modern());
        var runId = (await factory.GetHouseRunAsync())["id"]!.GetValue<Guid>();
        var appearance = TestAppearance.Modern(field, JsonNode.Parse(value));

        // Act
        var created = await client.PostAsJsonAsync(Projects, new { title = "Дом", runId, variantNumber = 1, appearance });
        var added = await client.PostAsJsonAsync($"{Projects}/{id}/versions", new { runId, variantNumber = 1, revision = 1, appearance });
        var repainted = await PostAsync(client, id, 1, 1, appearance);

        // Assert
        foreach (var response in new[] { created, added, repainted })
        {
            var body = await JsonAssert.GenericResponseAsync(response, HttpStatusCode.BadRequest);
            Assert.Contains($"appearance.{field}", Assert.Single(body["errors"]!.AsArray())!.GetValue<string>());
        }
        Assert.Equal(1, (await GetAsync(client, $"/{id}"))["revision"]!.GetValue<int>());
    }

    // ПТ-75: у квартиры фасада нет, но сбросить нечего — это не ошибка
    [Fact]
    public async Task AnyWrite_ApartmentAppearance_IsRejected()
    {
        // Arrange
        var client = await factory.CreateUserClientAsync();
        var id = await factory.CreateProjectAsync(client);
        var runId = (await factory.GetRunAsync())["id"]!.GetValue<Guid>();

        // Act
        var created = await client.PostAsJsonAsync(
            Projects, new { title = "Квартира", runId, variantNumber = 1, appearance = TestAppearance.Modern() });
        var repainted = await PostAsync(client, id, 1, 1, TestAppearance.Modern());

        // Assert
        foreach (var response in new[] { created, repainted })
        {
            var body = await JsonAssert.GenericResponseAsync(response, HttpStatusCode.BadRequest);
            Assert.Contains("appearance", Assert.Single(body["errors"]!.AsArray())!.GetValue<string>());
        }
    }

    // Забытое поле не должно молча сбросить фасад: к прежнему виду возвращает только явный null
    [Theory]
    [InlineData("""{ "sourceVersionNumber": 1, "revision": 1 }""")]
    [InlineData("""{ "sourceVersionNumber": 1, "appearance": null }""")]
    [InlineData("""{ "revision": 1, "appearance": null }""")]
    public async Task AddAppearanceVersion_MissingField_ReturnsBadRequest(string json)
    {
        // Arrange
        var (client, id) = await CreateProjectAsync(TestAppearance.Modern());

        // Act
        var response = await client.PostAsJsonAsync($"{Projects}/{id}/appearance-versions", JsonNode.Parse(json));

        // Assert
        await JsonAssert.GenericResponseAsync(response, HttpStatusCode.BadRequest);
        AssertSame(TestAppearance.Modern(), (await GetAsync(client, $"/{id}"))["appearance"]);
    }

    // ПТ-76
    [Fact]
    public async Task AddAppearanceVersion_ForeignProjectOrVersion_ReturnsNotFound()
    {
        // Arrange: у соседа есть версия 2, у нас её нет
        var (client, id) = await CreateProjectAsync(TestAppearance.Modern());
        var (neighbour, otherId) = await CreateProjectAsync(TestAppearance.Modern());
        await JsonAssert.GenericResponseAsync(await PostAsync(neighbour, otherId, 1, 1, TestAppearance.Brick()), HttpStatusCode.Created);

        // Act
        var foreignProject = await PostAsync(client, otherId, 1, 2, TestAppearance.Brick());
        var foreignVersion = await PostAsync(client, id, sourceVersionNumber: 2, revision: 1, TestAppearance.Brick());

        // Assert
        await JsonAssert.GenericResponseAsync(foreignProject, HttpStatusCode.NotFound);
        await JsonAssert.GenericResponseAsync(foreignVersion, HttpStatusCode.NotFound);
        Assert.Equal(1, (await GetAsync(client, $"/{id}"))["revision"]!.GetValue<int>());
        Assert.Equal(2, (await GetAsync(neighbour, $"/{otherId}"))["revision"]!.GetValue<int>());
    }

    [Fact]
    public async Task GetMine_OwnProjects_ShowsStyleWithoutPlan()
    {
        // Arrange
        var user = await factory.CreateUserClientAsync();
        var plainId = await factory.CreateHouseProjectAsync(user, appearance: null);
        var paintedId = await factory.CreateHouseProjectAsync(user, TestAppearance.Modern());
        await JsonAssert.GenericResponseAsync(await PostAsync(user, paintedId, 1, 1, TestAppearance.Brick()), HttpStatusCode.Created);

        // Act
        var items = (await GetAsync(user, "")).AsArray();

        // Assert
        var painted = items.Single(i => i!["id"]!.GetValue<Guid>() == paintedId)!;
        Assert.Equal(("brick", "red"), (painted["styleId"]!.GetValue<string>(), painted["variantId"]!.GetValue<string>()));
        Assert.Null(painted["plan"]);
        Assert.Null(items.Single(i => i!["id"]!.GetValue<Guid>() == plainId)!["styleId"]);
    }

    /// <summary>Проект гостя. Возвращённый клиент уже знает ключ черновика.</summary>
    private async Task<(HttpClient Client, Guid Id)> CreateProjectAsync(JsonNode? appearance)
    {
        var client = factory.CreateClient();
        var runId = (await factory.GetHouseRunAsync())["id"]!.GetValue<Guid>();
        var response = await client.PostAsJsonAsync(Projects, new { title = "Дом", runId, variantNumber = 1, appearance });
        var data = (await JsonAssert.GenericResponseAsync(response, HttpStatusCode.Created))["data"]!;
        client.DefaultRequestHeaders.Add("X-Draft-Key", data["draftKey"]!.GetValue<string>());
        return (client, data["id"]!.GetValue<Guid>());
    }

    private static Task<HttpResponseMessage> PostAsync(
        HttpClient client, Guid id, int sourceVersionNumber, int revision, JsonNode? appearance) =>
        client.PostAsJsonAsync($"{Projects}/{id}/appearance-versions", new { sourceVersionNumber, revision, appearance });

    private static async Task<JsonNode> GetAsync(HttpClient client, string path) =>
        (await JsonAssert.GenericResponseAsync(await client.GetAsync(Projects + path), HttpStatusCode.OK))["data"]!;

    private static void AssertSame(JsonNode expected, JsonNode? actual) =>
        Assert.True(JsonNode.DeepEquals(expected, actual), $"Ожидалось {expected.ToJsonString()}, получено {actual?.ToJsonString()}");
}
