using System.Diagnostics;
using HomeVision.Application.DTOs;
using HomeVision.Domain.Entities;
using HomeVision.Domain.Planning;
using HomeVision.Infrastructure.Identity;
using HomeVision.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;

namespace HomeVision.Infrastructure.Tests;

/// <summary>Маркетплейс на настоящем PostgreSQL: скорость поиска, left join, уникальность и одновременные запросы.</summary>
public class MarketplacePostgresTests(PostgresDatabase database) : IClassFixture<PostgresDatabase>
{
    // Н-03
    [PostgresFact]
    public async Task GetPage_TenThousandListings_TakesLessThanSecond()
    {
        // Arrange: одна публикация с настоящим планом и её копии
        var author = new AppUser();
        var tag = CreateTag();
        var listing = CreateListing(author, tag);
        await SaveAsync(author, listing);
        await using var context = database.CreateContext();
        await context.Database.ExecuteSqlAsync($"""
            INSERT INTO listings (id, author_id, title, description, terms, price, currency, status, plan, mode, total_area_m2,
                                  width_mm, length_mm, floors, bedrooms, has_garage, has_pool, created_at)
            SELECT gen_random_uuid(), author_id, 'Дом ' || n, description, terms, price, currency, status, plan, mode, 50 + n % 300,
                   width_mm, length_mm, floors, bedrooms, n % 2 = 0, has_pool, created_at - n * interval '1 minute'
            FROM listings, generate_series(1, 9999) n
            WHERE id = {listing.Id}
            """);
        await context.Database.ExecuteSqlAsync($"""
            INSERT INTO listing_tags (listings_id, tags_id)
            SELECT id, {tag.Id} FROM listings WHERE author_id = {author.Id} AND id <> {listing.Id}
            """);
        var repository = new ListingRepository(context);
        await repository.GetPageAsync(new ListingQuery(), CancellationToken.None);    // подключение и разбор LINQ не измеряются

        // Act
        var watch = Stopwatch.StartNew();
        var last = await repository.GetPageAsync(
            new ListingQuery { Tag = tag.Name, PageNumber = 200, PageSize = 50 }, CancellationToken.None);
        var lastTime = watch.Elapsed;
        watch.Restart();
        var filtered = await repository.GetPageAsync(
            new ListingQuery { Title = "дом", Mode = PlanMode.House, MaxAreaM2 = 200, HasGarage = true, Tag = tag.Name, PageNumber = 2 },
            CancellationToken.None);
        var filteredTime = watch.Elapsed;

        // Assert
        Assert.Equal((10_000, 50), (last.TotalRecords, last.Data!.Count));
        Assert.All(filtered.Data!, l => Assert.True(l is { HasGarage: true, TotalAreaM2: <= 200, Mode: PlanMode.House }));
        Assert.NotEmpty(filtered.Data!);
        Assert.InRange(lastTime, TimeSpan.Zero, TimeSpan.FromSeconds(1));
        Assert.InRange(filteredTime, TimeSpan.Zero, TimeSpan.FromSeconds(1));
    }

    [PostgresFact]
    public async Task Find_WithAndWithoutProfile_ReturnsListing()
    {
        // Arrange
        var (known, unknown) = (new AppUser(), new AppUser());
        var (first, second) = (CreateListing(known, CreateTag()), CreateListing(unknown, CreateTag()));
        await SaveAsync(known, unknown, first, second, new AuthorProfile { UserId = known.Id, DisplayName = "Студия" });
        await using var context = database.CreateContext();
        var repository = new ListingRepository(context);

        // Act
        var withProfile = (await repository.FindWithAuthorAsync(first.Id, CancellationToken.None))!;
        var withoutProfile = (await repository.FindWithAuthorAsync(second.Id, CancellationToken.None))!;
        var tags = await repository.GetTagNamesAsync(CancellationToken.None);

        // Assert
        Assert.Equal(("Студия", null), (withProfile.Profile?.DisplayName, withoutProfile.Profile?.DisplayName));
        Assert.Equal(first.Tags[0].Name, Assert.Single(withProfile.Listing.Tags).Name);
        PlanAssert.Equal(ControlApartment.Create(), withProfile.Listing.Plan);
        Assert.Contains(first.Tags[0].Name, tags);
    }

    // Автор снял публикацию, пока менеджер её возвращал: снятая не должна снова открыться
    [PostgresFact]
    public async Task TrySave_RemovedWhileShown_StaysRemoved()
    {
        // Arrange
        var author = new AppUser();
        var listing = CreateListing(author, CreateTag());
        listing.Status = ListingStatus.Hidden;
        await SaveAsync(author, listing);
        await using var authorContext = database.CreateContext();
        await using var managerContext = database.CreateContext();
        var (byAuthor, byManager) = (new ListingRepository(authorContext), new ListingRepository(managerContext));
        (await byAuthor.FindAsync(listing.Id, CancellationToken.None))!.Status = ListingStatus.Removed;
        (await byManager.FindAsync(listing.Id, CancellationToken.None))!.Status = ListingStatus.Published;

        // Act
        var removed = await byAuthor.TrySaveAsync(CancellationToken.None);
        var shown = await byManager.TrySaveAsync(CancellationToken.None);

        // Assert
        Assert.Equal((true, false), (removed, shown));
        await using var context = database.CreateContext();
        Assert.Null(await new ListingRepository(context).FindAsync(listing.Id, CancellationToken.None));
    }

    [PostgresFact]
    public async Task TrySave_SameTagOrRequestAtOnce_SecondReturnsFalse()
    {
        // Arrange
        var (author, buyer) = (new AppUser(), new AppUser { FullName = "Покупатель" });
        var listing = CreateListing(author, CreateTag());
        await SaveAsync(author, buyer, listing);

        // Act
        var requests = (await AddRequestAsync(), await AddRequestAsync());
        var name = $"tag-{Guid.NewGuid()}";
        var tags = (await AddListingAsync(name), await AddListingAsync(name));

        // Assert
        Assert.Equal((true, false), requests);
        Assert.Equal((true, false), tags);
        await using var context = database.CreateContext();
        var incoming = await new AccessRequestRepository(context).GetIncomingAsync(author.Id, new PageQuery(), CancellationToken.None);
        Assert.Equal("Покупатель", Assert.Single(incoming.Data!).BuyerName);

        async Task<bool> AddRequestAsync()
        {
            await using var context = database.CreateContext();
            var repository = new AccessRequestRepository(context);
            repository.Add(new AccessRequest { ListingId = listing.Id, BuyerId = buyer.Id });
            return await repository.TrySaveAsync(CancellationToken.None);
        }

        async Task<bool> AddListingAsync(string tagName)
        {
            await using var context = database.CreateContext();
            var repository = new ListingRepository(context);
            repository.Add(CreateListing(author, new Tag { Name = tagName }));
            return await repository.TrySaveAsync(CancellationToken.None);
        }
    }

    // У копии из маркетплейса анкеты нет
    [PostgresFact]
    public async Task SaveProject_CopyWithoutBrief_IsStored()
    {
        // Arrange
        var author = new AppUser();
        var listing = CreateListing(author, CreateTag());
        var project = new Project
        {
            OwnerId = author.Id,
            Title = "Копия",
            SourceListingId = listing.Id,
            Versions = [new ProjectVersion { Number = 1, Plan = listing.Plan, SchemaVersion = 1 }]
        };

        // Act
        await SaveAsync(author, listing);
        await SaveAsync(project);

        // Assert
        await using var context = database.CreateContext();
        Assert.Null((await context.ProjectVersions.SingleAsync(v => v.ProjectId == project.Id)).Brief);
    }

    private async Task SaveAsync(params object[] entities)
    {
        await using var context = database.CreateContext();
        context.AddRange(entities);
        await context.SaveChangesAsync();
    }

    private static Tag CreateTag() => new() { Name = $"tag-{Guid.NewGuid()}" };

    private static Listing CreateListing(AppUser author, Tag tag) => new()
    {
        Id = Guid.NewGuid(),
        AuthorId = author.Id,
        Title = "Дом",
        Plan = ControlApartment.Create(),
        Mode = PlanMode.House,
        TotalAreaM2 = 150,
        CreatedAt = DateTime.UtcNow,
        Tags = [tag]
    };
}
