using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using HomeVision.Domain.Entities;
using HomeVision.Domain.Planning;
using static HomeVision.WebApi.Tests.MarketplaceClient;

namespace HomeVision.WebApi.Tests;

public class ListingsControllerTests(ProjectApiFactory factory) : IClassFixture<ProjectApiFactory>
{
    private const string Tags = "/api/v1/tags";

    // ПТ-31
    [Fact]
    public async Task Search_HouseUpTo200WithGarage_ReturnsMatchingSecondPage()
    {
        // Arrange
        var authorId = (await factory.CreateUserClientAsync()).GetUserId();
        var tag = new Tag { Name = $"пт31-{Guid.NewGuid():N}"[..30] };
        var apartment = CreateHouse(authorId, tag);
        apartment.Mode = PlanMode.Apartment;
        var hidden = CreateHouse(authorId, tag);
        hidden.Status = ListingStatus.Hidden;
        var removed = CreateHouse(authorId, tag);
        removed.Status = ListingStatus.Removed;
        await factory.AddListingsAsync([
            .. Enumerable.Range(1, 12).Select(i => CreateHouse(authorId, tag, areaM2: i == 12 ? 200 : 100 + i, minute: i)),
            CreateHouse(authorId, tag, areaM2: 200.01m), CreateHouse(authorId, tag, hasGarage: false), apartment, hidden, removed]);
        var filter = $"{Listings}?mode=house&maxAreaM2=200&hasGarage=true&tag={tag.Name}&pageSize=5";

        // Act
        var pages = new List<JsonNode>();
        for (var number = 1; number <= 3; number++)
            pages.Add(await JsonAssert.GenericResponseAsync(await factory.CreateClient().GetAsync($"{filter}&pageNumber={number}"), HttpStatusCode.OK));

        // Assert
        var second = pages[1];
        Assert.Equal((12, 3, 2), (second["totalRecords"]!.GetValue<int>(), second["totalPages"]!.GetValue<int>(), second["pageNumber"]!.GetValue<int>()));
        Assert.All(second["data"]!.AsArray(), item =>
        {
            Assert.Equal("house", item!["mode"]!.GetValue<string>());
            Assert.True(item["totalAreaM2"]!.GetValue<decimal>() <= 200);
            Assert.True(item["hasGarage"]!.GetValue<bool>());
            Assert.Null(item["plan"]);    // API-06
            Assert.Null(item["authorName"]);    // профиля автора нет, а публикация в списке есть
        });
        var titles = pages.SelectMany(p => p["data"]!.AsArray()).Select(i => i!["title"]!.GetValue<string>()).ToList();
        Assert.Equal(Enumerable.Range(1, 12).Reverse().Select(i => $"Дом {i}"), titles);    // новые сверху, без пересечений
    }

    // ПТ-32
    [Fact]
    public async Task Update_AfterSearch_NewDataIsVisibleAtOnce()
    {
        // Arrange
        var author = await factory.CreateUserClientAsync();
        var (oldTag, newTag) = ($"old-{Guid.NewGuid():N}"[..30], $"new-{Guid.NewGuid():N}"[..30]);
        var id = await factory.PublishAsync(author, "Старое имя", oldTag);
        var guest = factory.CreateClient();
        foreach (var url in new[] { $"{Listings}?tag={oldTag}", $"{Listings}?tag={newTag}", $"{Listings}/{id}", Tags })
            await JsonAssert.GenericResponseAsync(await guest.GetAsync(url), HttpStatusCode.OK);    // теперь всё в кэше

        // Act
        var update = await author.PutAsJsonAsync(
            $"{Listings}/{id}", new { title = "Новое имя", description = "Новое описание", terms = "", tags = new[] { $" {newTag.ToUpperInvariant()} ", newTag } });

        // Assert
        await JsonAssert.GenericResponseAsync(update, HttpStatusCode.OK);
        Assert.Empty(await GetDataAsync(guest, $"{Listings}?tag={oldTag}"));
        var found = Assert.Single(await GetDataAsync(guest, $"{Listings}?tag={newTag}"))!;
        Assert.Equal("Новое имя", found["title"]!.GetValue<string>());
        Assert.Equal(newTag, Assert.Single(found["tags"]!.AsArray())!.GetValue<string>());    // без повторов, строчными
        var listing = (await JsonAssert.GenericResponseAsync(await guest.GetAsync($"{Listings}/{id}"), HttpStatusCode.OK))["data"]!;
        Assert.Equal("Новое описание", listing["description"]!.GetValue<string>());
        var tags = (await GetDataAsync(guest, Tags)).Select(t => t!.GetValue<string>()).ToList();
        Assert.Contains(newTag, tags);
        Assert.DoesNotContain(oldTag, tags);
    }

    // ПТ-34, Б-12
    [Fact]
    public async Task SetPrice_ByCaller_AllowsOnlyVerifiedAuthor()
    {
        // Arrange
        var unverified = await factory.CreateUserClientAsync();
        var verified = await factory.CreateVerifiedAuthorAsync();
        var foreignId = await factory.PublishAsync(unverified);
        var ownId = await factory.PublishAsync(verified);
        var price = new { price = 99.5, currency = "USD" };

        // Act
        var byGuest = await factory.CreateClient().PutAsJsonAsync($"{Listings}/{foreignId}/price", price);
        var byUnverified = await unverified.PutAsJsonAsync($"{Listings}/{foreignId}/price", price);
        var byOther = await verified.PutAsJsonAsync($"{Listings}/{foreignId}/price", price);
        var byAuthor = await verified.PutAsJsonAsync($"{Listings}/{ownId}/price", price);

        // Assert
        await JsonAssert.GenericResponseAsync(byGuest, HttpStatusCode.Unauthorized);
        await JsonAssert.GenericResponseAsync(byUnverified, HttpStatusCode.Forbidden);
        await JsonAssert.GenericResponseAsync(byOther, HttpStatusCode.NotFound);
        var data = (await JsonAssert.GenericResponseAsync(byAuthor, HttpStatusCode.OK))["data"]!;
        Assert.Equal((99.5m, "USD"), (data["price"]!.GetValue<decimal>(), data["currency"]!.GetValue<string>()));
        var foreign = await JsonAssert.GenericResponseAsync(await unverified.GetAsync($"{Listings}/{foreignId}"), HttpStatusCode.OK);
        Assert.Equal(0, foreign["data"]!["price"]!.GetValue<decimal>());
    }

    [Theory]
    [InlineData("""{ "currency": "USD" }""", "price")]
    [InlineData("""{ "price": -1, "currency": "USD" }""", "price")]
    [InlineData("""{ "price": 1.005, "currency": "USD" }""", "price")]
    [InlineData("""{ "price": 5 }""", "currency")]
    [InlineData("""{ "price": 5, "currency": "usd" }""", "currency")]
    [InlineData("""{ "price": 5, "currency": "USD\n" }""", "currency")]
    public async Task SetPrice_InvalidValue_ReturnsError(string json, string field)
    {
        // Arrange
        var author = await factory.CreateVerifiedAuthorAsync();
        var id = await factory.PublishAsync(author);

        // Act
        var response = await author.PutAsJsonAsync($"{Listings}/{id}/price", JsonNode.Parse(json));

        // Assert
        var body = await JsonAssert.GenericResponseAsync(response, HttpStatusCode.BadRequest);
        Assert.Contains(field, Assert.Single(body["errors"]!.AsArray())!.GetValue<string>());
    }

    // ПТ-36
    [Fact]
    public async Task SetVisibility_ManagerHides_ListingDisappearsForOthers()
    {
        // Arrange
        var author = await factory.CreateUserClientAsync();
        var manager = await factory.CreateManagerAsync();
        var other = await factory.CreateUserClientAsync();
        var guest = factory.CreateClient();
        var tag = $"пт36-{Guid.NewGuid():N}"[..30];
        var id = await factory.PublishAsync(author, "Дом", tag);
        Assert.Single(await GetDataAsync(guest, $"{Listings}?tag={tag}"));

        // Act
        var byCustomer = await author.PutAsJsonAsync($"{Listings}/{id}/visibility", new { isVisible = false });
        var byManager = await manager.PutAsJsonAsync($"{Listings}/{id}/visibility", new { isVisible = false });

        // Assert
        await JsonAssert.GenericResponseAsync(byCustomer, HttpStatusCode.Forbidden);
        await JsonAssert.GenericResponseAsync(byManager, HttpStatusCode.OK);
        Assert.Empty(await GetDataAsync(guest, $"{Listings}?tag={tag}"));
        Assert.DoesNotContain(await GetDataAsync(guest, Tags), t => t!.GetValue<string>() == tag);
        await JsonAssert.GenericResponseAsync(await guest.GetAsync($"{Listings}/{id}"), HttpStatusCode.NotFound);
        await JsonAssert.GenericResponseAsync(await other.GetAsync($"{Listings}/{id}"), HttpStatusCode.NotFound);
        await JsonAssert.GenericResponseAsync(await other.PostAsync($"{Listings}/{id}/copy", null), HttpStatusCode.NotFound);
        var own = await JsonAssert.GenericResponseAsync(await author.GetAsync($"{Listings}/{id}"), HttpStatusCode.OK);
        Assert.Equal("hidden", own["data"]!["status"]!.GetValue<string>());
        await JsonAssert.GenericResponseAsync(await manager.GetAsync($"{Listings}/{id}"), HttpStatusCode.OK);

        await manager.PutAsJsonAsync($"{Listings}/{id}/visibility", new { isVisible = true });
        await JsonAssert.GenericResponseAsync(await guest.GetAsync($"{Listings}/{id}"), HttpStatusCode.OK);
        Assert.Single(await GetDataAsync(guest, $"{Listings}?tag={tag}"));
    }

    // API-08: цену и статус общий запрос не меняет
    [Fact]
    public async Task Publish_OwnProject_IsFreeAndTakesSizesFromPlan()
    {
        // Arrange
        var author = await factory.CreateUserClientAsync();
        var projectId = await factory.CreateProjectAsync(author);

        // Act
        var response = await author.PostAsJsonAsync(Listings, new
        {
            projectId,
            versionNumber = 1,
            title = " Квартира ",
            description = "Описание",
            price = 500,
            status = "hidden",
            authorId = "other",
            totalAreaM2 = 1
        });

        // Assert
        var data = (await JsonAssert.GenericResponseAsync(response, HttpStatusCode.Created))["data"]!;
        Assert.Equal(("Квартира", 0m, "published", author.GetUserId()), (data["title"]!.GetValue<string>(),
            data["price"]!.GetValue<decimal>(), data["status"]!.GetValue<string>(), data["authorId"]!.GetValue<string>()));
        Assert.Equal((64.94m, 9870, 6580, 1), (data["totalAreaM2"]!.GetValue<decimal>(), data["widthMm"]!.GetValue<int>(),
            data["lengthMm"]!.GetValue<int>(), data["floors"]!.GetValue<int>()));
        Assert.NotEmpty(data["plan"]!["floors"]![0]!["walls"]!.AsArray());
    }

    [Fact]
    public async Task Publish_NotOwnProject_ReturnsNotFound()
    {
        // Arrange
        var owner = await factory.CreateUserClientAsync();
        var stranger = await factory.CreateUserClientAsync();
        var ownId = await factory.CreateProjectAsync(owner);
        var draftId = await factory.CreateProjectAsync(factory.CreateClient());

        // Act, Assert
        await AssertAsync(factory.CreateClient(), ownId, 1, HttpStatusCode.Unauthorized);
        await AssertAsync(stranger, ownId, 1, HttpStatusCode.NotFound);
        await AssertAsync(owner, draftId, 1, HttpStatusCode.NotFound);
        await AssertAsync(owner, ownId, 2, HttpStatusCode.NotFound);

        static async Task AssertAsync(HttpClient client, Guid projectId, int versionNumber, HttpStatusCode expected) =>
            await JsonAssert.GenericResponseAsync(
                await client.PostAsJsonAsync(Listings, new { projectId, versionNumber, title = "Дом", description = "" }), expected);
    }

    [Fact]
    public async Task Publish_InvalidTags_ReturnsError()
    {
        // Arrange
        var author = await factory.CreateUserClientAsync();
        var projectId = await factory.CreateProjectAsync(author);

        // Act
        var tooLong = await PublishAsync([new string('а', 31)]);
        var tooMany = await PublishAsync([.. Enumerable.Range(1, 11).Select(i => $"метка {i}")]);
        var blank = await PublishAsync(["  ", null]);

        // Assert
        await JsonAssert.GenericResponseAsync(tooLong, HttpStatusCode.BadRequest);
        await JsonAssert.GenericResponseAsync(tooMany, HttpStatusCode.BadRequest);
        await JsonAssert.GenericResponseAsync(blank, HttpStatusCode.BadRequest);

        Task<HttpResponseMessage> PublishAsync(string?[] tags) =>
            author.PostAsJsonAsync(Listings, new { projectId, versionNumber = 1, title = "Дом", tags });
    }

    // Б-13
    [Fact]
    public async Task ChangeOrRemove_ForeignListing_ReturnsNotFound()
    {
        // Arrange
        var id = await factory.PublishAsync(await factory.CreateUserClientAsync());
        var stranger = await factory.CreateUserClientAsync();

        // Act
        var update = await stranger.PutAsJsonAsync($"{Listings}/{id}", new { title = "Чужое" });
        var remove = await stranger.DeleteAsync($"{Listings}/{id}");

        // Assert
        await JsonAssert.GenericResponseAsync(update, HttpStatusCode.NotFound);
        await JsonAssert.GenericResponseAsync(remove, HttpStatusCode.NotFound);
        await JsonAssert.GenericResponseAsync(await stranger.GetAsync($"{Listings}/{id}"), HttpStatusCode.OK);
    }

    [Fact]
    public async Task Remove_OwnListing_IsGoneForEveryoneAndCopyStays()
    {
        // Arrange
        var author = await factory.CreateUserClientAsync();
        var manager = await factory.CreateManagerAsync();
        var id = await factory.PublishAsync(author);
        var copyId = GetId(await JsonAssert.GenericResponseAsync(await manager.PostAsync($"{Listings}/{id}/copy", null), HttpStatusCode.Created));

        // Act
        var response = await author.DeleteAsync($"{Listings}/{id}");

        // Assert
        await JsonAssert.GenericResponseAsync(response, HttpStatusCode.OK);
        await JsonAssert.GenericResponseAsync(await author.GetAsync($"{Listings}/{id}"), HttpStatusCode.NotFound);
        var restored = await manager.PutAsJsonAsync($"{Listings}/{id}/visibility", new { isVisible = true });
        await JsonAssert.GenericResponseAsync(restored, HttpStatusCode.NotFound);
        await JsonAssert.GenericResponseAsync(await manager.GetAsync($"/api/v1/projects/{copyId}"), HttpStatusCode.OK);
    }

    // Согласовано с автором: дом с отступом 1 м, его можно повернуть. Дом 12 × 9 м
    [Theory]
    [InlineData(14_000, 11_000, true, false)]
    [InlineData(14_000, 14_000, true, false)]
    [InlineData(13_999, 11_000, false, false)]
    [InlineData(14_000, 10_999, false, false)]
    [InlineData(11_000, 14_000, true, true)]
    [InlineData(11_000, 13_999, false, false)]
    public async Task FitCheck_House_ComparesSizesWithMargins(int widthMm, int lengthMm, bool fits, bool isRotated)
    {
        // Arrange
        var authorId = (await factory.CreateUserClientAsync()).GetUserId();
        var house = CreateHouse(authorId, new Tag { Name = Guid.NewGuid().ToString("N")[..30] });
        await factory.AddListingsAsync(house);

        // Act
        var response = await factory.CreateClient().PostAsJsonAsync($"{Listings}/{house.Id}/fit-check", new { widthMm, lengthMm });

        // Assert
        var data = (await JsonAssert.GenericResponseAsync(response, HttpStatusCode.OK))["data"]!;
        Assert.Equal((fits, isRotated, 1_000),
            (data["fits"]!.GetValue<bool>(), data["isRotated"]!.GetValue<bool>(), data["marginMm"]!.GetValue<int>()));
    }

    [Fact]
    public async Task FitCheck_ApartmentOrWrongSite_ReturnsError()
    {
        // Arrange
        var id = await factory.PublishAsync(await factory.CreateUserClientAsync());
        var client = factory.CreateClient();

        // Act
        var apartment = await client.PostAsJsonAsync($"{Listings}/{id}/fit-check", new { widthMm = 20_000, lengthMm = 20_000 });
        var withoutLength = await client.PostAsJsonAsync($"{Listings}/{id}/fit-check", new { widthMm = 20_000 });
        var unknown = await client.PostAsJsonAsync($"{Listings}/{Guid.NewGuid()}/fit-check", new { widthMm = 20_000, lengthMm = 20_000 });

        // Assert
        await JsonAssert.GenericResponseAsync(apartment, HttpStatusCode.BadRequest);
        await JsonAssert.GenericResponseAsync(withoutLength, HttpStatusCode.BadRequest);
        await JsonAssert.GenericResponseAsync(unknown, HttpStatusCode.NotFound);
    }

    // К-02: имя автора меняется в другом месте, но лежит в кэше публикации
    [Fact]
    public async Task UpdateProfile_AuthorName_ChangesInCachedListing()
    {
        // Arrange
        var author = await factory.CreateUserClientAsync();
        var tag = $"имя-{Guid.NewGuid():N}"[..30];
        var id = await factory.PublishAsync(author, "Дом", tag);
        var before = await JsonAssert.GenericResponseAsync(await author.GetAsync($"{Listings}/{id}"), HttpStatusCode.OK);
        await author.GetAsync($"{Listings}?tag={tag}");

        // Act
        await author.PutAsJsonAsync("/api/v1/auth/me/profile", new { fullName = "Иван", displayName = "Студия «Дом»" });

        // Assert
        Assert.Null(before["data"]!["authorName"]);
        var after = await JsonAssert.GenericResponseAsync(await author.GetAsync($"{Listings}/{id}"), HttpStatusCode.OK);
        Assert.Equal("Студия «Дом»", after["data"]!["authorName"]!.GetValue<string>());
        Assert.Equal("Студия «Дом»", Assert.Single(await GetDataAsync(author, $"{Listings}?tag={tag}"))!["authorName"]!.GetValue<string>());
    }

    // API-23: читать маркетплейс можно с любого сайта, менять — только со своего
    [Fact]
    public async Task Cors_AnySite_CanOnlyReadListings()
    {
        // Arrange
        var id = await factory.PublishAsync(await factory.CreateUserClientAsync());
        var client = factory.CreateClient();

        // Act, Assert
        foreach (var url in new[] { Listings, $"{Listings}/{id}", Tags })
            Assert.Equal("*", await GetAllowedOriginAsync(HttpMethod.Get, url, "https://any.test"));
        Assert.Null(await GetAllowedOriginAsync(HttpMethod.Options, Listings, "https://any.test"));
        Assert.Equal(ApiFactory.AllowedOrigin, await GetAllowedOriginAsync(HttpMethod.Options, Listings, ApiFactory.AllowedOrigin));

        async Task<string?> GetAllowedOriginAsync(HttpMethod method, string url, string origin)
        {
            var request = new HttpRequestMessage(method, url);
            request.Headers.Add("Origin", origin);
            if (method == HttpMethod.Options)
                request.Headers.Add("Access-Control-Request-Method", "POST");
            var response = await client.SendAsync(request);
            return response.Headers.TryGetValues("Access-Control-Allow-Origin", out var values) ? values.Single() : null;
        }
    }

    // ПТ-79: перекрашенная копия остаётся чужой работой, в том числе ветка от первой версии
    [Fact]
    public async Task Publish_RepaintedCopy_IsRejectedUntilOwnRun()
    {
        // Arrange
        var author = await factory.CreateUserClientAsync();
        var user = await factory.CreateUserClientAsync();
        var projectId = await factory.CreateHouseProjectAsync(author, TestAppearance.Modern());
        var published = await PublishVersionAsync(author, projectId, 1);
        var listingId = MarketplaceClient.GetId(await JsonAssert.GenericResponseAsync(published, HttpStatusCode.Created));
        var copied = await user.PostAsync($"{Listings}/{listingId}/copy", null);
        var copyId = MarketplaceClient.GetId(await JsonAssert.GenericResponseAsync(copied, HttpStatusCode.Created));
        await RepaintAsync(user, copyId, sourceVersionNumber: 1, revision: 1, TestAppearance.Brick());
        await RepaintAsync(user, copyId, sourceVersionNumber: 2, revision: 2, appearance: null);
        await RepaintAsync(user, copyId, sourceVersionNumber: 1, revision: 3, TestAppearance.Brick());
        var runId = (await factory.GetHouseRunAsync())["id"]!.GetValue<Guid>();
        var own = await user.PostAsJsonAsync(
            $"/api/v1/projects/{copyId}/versions", new { runId, variantNumber = 1, revision = 4, appearance = TestAppearance.Brick() });
        await JsonAssert.GenericResponseAsync(own, HttpStatusCode.Created);
        await RepaintAsync(user, copyId, sourceVersionNumber: 5, revision: 5, TestAppearance.Modern());
        await author.DeleteAsync($"{Listings}/{listingId}");    // запрет не зависит от исходной публикации

        // Act, Assert
        for (var number = 1; number <= 4; number++)
            await JsonAssert.GenericResponseAsync(await PublishVersionAsync(user, copyId, number), HttpStatusCode.BadRequest);
        await JsonAssert.GenericResponseAsync(await PublishVersionAsync(user, copyId, 5), HttpStatusCode.Created);
        await JsonAssert.GenericResponseAsync(await PublishVersionAsync(user, copyId, 6), HttpStatusCode.Created);
    }

    // ПТ-77
    [Fact]
    public Task Publish_ThenRepaintProject_ListingKeepsFirstLook() => CheckListingKeepsLookAsync(factory);

    /// <summary>Публикация не меняется вместе с проектом. RedisDownTests проверяет то же без Redis.</summary>
    internal static async Task CheckListingKeepsLookAsync(ProjectApiFactory factory)
    {
        // Arrange
        var author = await factory.CreateUserClientAsync();
        var guest = factory.CreateClient();
        var projectId = await factory.CreateHouseProjectAsync(author, TestAppearance.Modern());
        var tag = $"пт77-{Guid.NewGuid():N}"[..30];
        var published = (await JsonAssert.GenericResponseAsync(
            await PublishVersionAsync(author, projectId, 1, tag), HttpStatusCode.Created))["data"]!;
        var id = published["id"]!.GetValue<Guid>();

        // Act
        await RepaintAsync(author, projectId, sourceVersionNumber: 1, revision: 1, TestAppearance.Brick());

        // Assert: второе чтение — из кэша
        Assert.True(JsonNode.DeepEquals(TestAppearance.Modern(), published["appearance"]));
        for (var i = 0; i < 2; i++)
        {
            var listing = (await JsonAssert.GenericResponseAsync(await guest.GetAsync($"{Listings}/{id}"), HttpStatusCode.OK))["data"]!;
            Assert.True(JsonNode.DeepEquals(TestAppearance.Modern(), listing["appearance"]), listing["appearance"]?.ToJsonString());
            var item = Assert.Single(await GetDataAsync(guest, $"{Listings}?tag={Uri.EscapeDataString(tag)}"))!;
            Assert.Equal(("modern", "white"), (item["styleId"]!.GetValue<string>(), item["variantId"]!.GetValue<string>()));
            Assert.Null(item["plan"]);
        }
    }

    private static Task<HttpResponseMessage> PublishVersionAsync(HttpClient client, Guid projectId, int versionNumber, params string[] tags) =>
        client.PostAsJsonAsync(Listings, new { projectId, versionNumber, title = "Дом", tags });

    private static async Task RepaintAsync(HttpClient client, Guid id, int sourceVersionNumber, int revision, JsonNode? appearance)
    {
        var response = await client.PostAsJsonAsync(
            $"/api/v1/projects/{id}/appearance-versions", new { sourceVersionNumber, revision, appearance });
        await JsonAssert.GenericResponseAsync(response, HttpStatusCode.Created);
    }

    private static async Task<JsonArray> GetDataAsync(HttpClient client, string url) =>
        (await JsonAssert.GenericResponseAsync(await client.GetAsync(url), HttpStatusCode.OK))["data"]!.AsArray();
}
