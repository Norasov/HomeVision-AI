using AutoMapper;
using HomeVision.Application.DTOs;
using HomeVision.Application.Mapping;
using HomeVision.Application.Services;
using HomeVision.Domain.Entities;
using HomeVision.Domain.Planning;
using HomeVision.Infrastructure.Data;
using HomeVision.Infrastructure.Identity;
using HomeVision.Infrastructure.Jobs;
using HomeVision.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;

namespace HomeVision.Infrastructure.Tests;

/// <summary>Тест на настоящем PostgreSQL (Т-Д). Без переменной HOMEVISION_TEST_DB пропускается.</summary>
public sealed class PostgresFactAttribute : FactAttribute
{
    public PostgresFactAttribute()
    {
        if (PostgresDatabase.ServerConnectionString is null)
            Skip = "Не задана переменная HOMEVISION_TEST_DB со строкой подключения к PostgreSQL.";
    }
}

/// <summary>Создаёт миграциями отдельную базу для тестов и удаляет её в конце.</summary>
public sealed class PostgresDatabase : IAsyncLifetime
{
    public static string? ServerConnectionString => Environment.GetEnvironmentVariable("HOMEVISION_TEST_DB");

    private DbContextOptions<AppDbContext>? _options;

    public AppDbContext CreateContext() => new(_options!);

    public async Task InitializeAsync()
    {
        if (ServerConnectionString is null)
            return;

        var connection = new NpgsqlConnectionStringBuilder(ServerConnectionString)
        {
            Database = $"homevision_test_{Guid.NewGuid():N}"
        };
        _options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection.ConnectionString).Options;
        await using var context = CreateContext();
        await context.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        if (_options is null)
            return;

        await using var context = CreateContext();
        await context.Database.EnsureDeletedAsync();
    }
}

public class PostgresTests(PostgresDatabase database) : IClassFixture<PostgresDatabase>
{
    [PostgresFact]
    public async Task Migrate_EmptyDatabase_CreatesRoomTypes()
    {
        // Arrange
        await using var context = database.CreateContext();

        // Act
        var count = await context.RoomTypes.CountAsync();

        // Assert
        Assert.Equal(14, count);
    }

    [PostgresFact]
    public async Task SaveProject_WithPlan_StoresJsonbAndRestoresPlan()
    {
        // Arrange
        var project = CreateProject();
        await SaveAsync(project);
        await using var context = database.CreateContext();

        // Act
        var version = await context.ProjectVersions.SingleAsync(v => v.ProjectId == project.Id);
        var wallCount = await context.Database
            .SqlQuery<int>($"SELECT jsonb_array_length(plan->'floors'->0->'walls') AS \"Value\" FROM project_versions WHERE id = {version.Id}")
            .SingleAsync();

        // Assert
        PlanAssert.Equal(ControlApartment.Create(), version.Plan);
        Assert.Equal(16, wallCount);
        Assert.Equal(DateTimeKind.Utc, version.CreatedAt.Kind);
        Assert.InRange(version.CreatedAt, DateTime.UtcNow.AddMinutes(-5), DateTime.UtcNow.AddMinutes(5));
    }

    [PostgresFact]
    public async Task SaveVersion_DuplicateNumber_IsRejected()
    {
        // Arrange
        var project = CreateProject();
        project.Versions.Add(CreateVersion(number: 1));

        // Act
        var exception = await Record.ExceptionAsync(() => SaveAsync(project));

        // Assert
        var postgres = Assert.IsType<PostgresException>(Assert.IsType<DbUpdateException>(exception).InnerException);
        Assert.Equal(PostgresErrorCodes.UniqueViolation, postgres.SqlState);
    }

    [PostgresFact]
    public async Task DeleteRun_UsedByVersion_KeepsVersionWithoutRun()
    {
        // Arrange
        var project = CreateProject();
        project.Versions[0].Run = CreateRun();
        await SaveAsync(project);
        var runId = project.Versions[0].Run!.Id;

        // Act
        await using var context = database.CreateContext();
        await context.GenerationRuns.Where(r => r.Id == runId).ExecuteDeleteAsync();

        // Assert
        var version = await context.ProjectVersions.SingleAsync(v => v.ProjectId == project.Id);
        Assert.Null(version.RunId);
    }

    [PostgresFact]
    public async Task DeleteProject_WithListing_DeletesVersionsAndKeepsListing()
    {
        // Arrange
        var author = new AppUser { FullName = "Автор" };
        var project = CreateProject();
        var listing = new Listing
        {
            Id = Guid.NewGuid(),
            AuthorId = author.Id,
            ProjectVersion = project.Versions[0],
            Plan = ControlApartment.Create(),
            Tags = [new Tag { Id = Guid.NewGuid(), Name = $"tag-{Guid.NewGuid()}" }]
        };
        await SaveAsync(author, project, listing);

        // Act
        await using var context = database.CreateContext();
        await context.Projects.Where(p => p.Id == project.Id).ExecuteDeleteAsync();

        // Assert
        var saved = await context.Listings.Include(l => l.Tags).SingleAsync(l => l.Id == listing.Id);
        Assert.Null(saved.ProjectVersionId);
        Assert.Single(saved.Tags);
        PlanAssert.Equal(ControlApartment.Create(), saved.Plan);
        Assert.False(await context.ProjectVersions.AnyAsync(v => v.ProjectId == project.Id));
    }

    [PostgresFact]
    public async Task UpdateProject_StaleRevision_IsRejected()
    {
        // Arrange
        var project = CreateProject();
        await SaveAsync(project);
        await using var first = database.CreateContext();
        await using var second = database.CreateContext();
        var firstCopy = await first.Projects.SingleAsync(p => p.Id == project.Id);
        var secondCopy = await second.Projects.SingleAsync(p => p.Id == project.Id);
        firstCopy.Revision++;
        secondCopy.Revision++;
        await first.SaveChangesAsync();

        // Act
        var exception = await Record.ExceptionAsync(() => second.SaveChangesAsync());

        // Assert
        Assert.IsType<DbUpdateConcurrencyException>(exception);
    }

    // ПВ-05: анкета, настройки и результаты читаются такими же, какими сохранены
    [PostgresFact]
    public async Task SaveRun_WithResults_RestoresAllFields()
    {
        // Arrange
        var expected = CreateRun();
        await using (var context = database.CreateContext())
            await new GenerationRunRepository(context).AddAsync(expected, CancellationToken.None);

        // Act
        await using var reading = database.CreateContext();
        var actual = await new GenerationRunRepository(reading).FindAsync(expected.Id, CancellationToken.None);

        // Assert
        Assert.NotNull(actual);
        Assert.Equal(expected.Settings, actual.Settings);
        Assert.Equal(expected.Rejections, actual.Rejections);
        Assert.Equal(expected.Seed, actual.Seed);
        Assert.Equal(expected.Brief.Rooms, actual.Brief.Rooms);
        Assert.Equal(expected.Brief.WindowSides, actual.Brief.WindowSides);
        Assert.Equal(expected.Conflicts[0].CanChange, actual.Conflicts[0].CanChange);
        PlanAssert.Equal(expected.Variants[0], Assert.Single(actual.Variants));
    }

    // ПТ-15, если оба запроса прочитали проект одновременно
    [PostgresFact]
    public async Task TrySave_TwoVersionsAtOnce_SecondReturnsFalse()
    {
        // Arrange
        var project = CreateProject();
        await SaveAsync(project);
        await using var firstContext = database.CreateContext();
        await using var secondContext = database.CreateContext();
        var first = new ProjectRepository(firstContext);
        var second = new ProjectRepository(secondContext);
        foreach (var repository in new[] { first, second })
        {
            var copy = (await repository.FindAsync(project.Id, CancellationToken.None))!;
            copy.Versions.Add(CreateVersion(number: 2));
            copy.CurrentVersionNumber = 2;
            copy.Revision++;
        }

        // Act
        var firstSaved = await first.TrySaveAsync(CancellationToken.None);
        var secondSaved = await second.TrySaveAsync(CancellationToken.None);

        // Assert
        Assert.True(firstSaved);
        Assert.False(secondSaved);
        await using var context = database.CreateContext();
        Assert.Equal(2, await context.ProjectVersions.CountAsync(v => v.ProjectId == project.Id));
        Assert.Equal(2, (await context.Projects.SingleAsync(p => p.Id == project.Id)).Revision);
    }

    [PostgresFact]
    public async Task SaveVersion_WithAndWithoutAppearance_StoresJsonbOrNull()
    {
        // Arrange
        var user = new AppUser();
        var project = CreateProject();
        (project.OwnerId, project.CurrentVersionNumber) = (user.Id, 2);
        var painted = CreateVersion(number: 2);
        (painted.Appearance, painted.IsDerivedFromListing) = (TestLooks.Create(), true);
        project.Versions.Add(painted);
        await SaveAsync(user, project);
        await using var context = database.CreateContext();
        var repository = new ProjectRepository(context);

        // Act
        var versions = await context.ProjectVersions.Where(v => v.ProjectId == project.Id).OrderBy(v => v.Number).ToListAsync();
        var stored = await context.Database.SqlQuery<string>($"""
            SELECT coalesce(appearance->>'styleId' || ' ' || (appearance->>'risePer1000'), 'NULL') AS "Value"
            FROM project_versions WHERE project_id = {project.Id} ORDER BY number
            """).ToListAsync();
        var list = await repository.GetVersionsAsync(project.Id, new PageQuery(), CancellationToken.None);
        var mine = await repository.GetPageAsync(user.Id, new ProjectQuery(), CancellationToken.None);

        // Assert
        Assert.Equal([null, TestLooks.Create()], versions.Select(v => v.Appearance));
        Assert.Equal([false, true], versions.Select(v => v.IsDerivedFromListing));
        Assert.Equal(["NULL", "brick 800"], stored);
        Assert.Equal([("brick", "red"), (null, null)], list.Data!.Select(v => (v.StyleId, v.VariantId)));
        var item = Assert.Single(mine.Data!);
        Assert.Equal(("brick", "red"), (item.StyleId, item.VariantId));
    }

    // ПТ-80: запись из будущей версии каталога читается, а не ломает проект
    [PostgresFact]
    public async Task FindVersion_UnknownCatalog_ReturnsStoredCodes()
    {
        // Arrange
        var project = CreateProject();
        await SaveAsync(project);
        await using var context = database.CreateContext();
        await context.Database.ExecuteSqlAsync($$"""
            UPDATE project_versions SET appearance = '{"schemaVersion": 2, "catalogVersion": 7, "styleId": "gothic", "tower": 3}'::jsonb
            WHERE project_id = {{project.Id}}
            """);

        // Act
        var version = (await new ProjectRepository(context).FindVersionAsync(project.Id, 1, CancellationToken.None))!;

        // Assert
        Assert.Equal((7, "gothic", null), (version.Appearance!.CatalogVersion, version.Appearance.StyleId, version.Appearance.VariantId));
        PlanAssert.Equal(ControlApartment.Create(), version.Plan);
    }

    // ПТ-74, если оба запроса прочитали проект одновременно: сохраняется ровно одно оформление
    [PostgresFact]
    public async Task AddAppearanceVersion_ManyAtOnce_SavesOne()
    {
        // Arrange
        var user = new AppUser();
        var project = CreateProject();
        project.OwnerId = user.Id;
        project.Versions[0].Appearance = TestLooks.Create();
        project.Versions[0].Run = CreateRun();
        await SaveAsync(user, project);
        await using (var context = database.CreateContext())
            await context.GenerationRuns.Where(r => r.Id == project.Versions[0].Run!.Id).ExecuteDeleteAsync();    // ПТ-73

        // Act
        var codes = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => Task.Run(ResetAsync)));

        // Assert
        Assert.Equal([201, 409, 409, 409, 409], codes.Order());
        await using var reading = database.CreateContext();
        var versions = await reading.ProjectVersions.Where(v => v.ProjectId == project.Id).OrderBy(v => v.Number).ToListAsync();
        Assert.Equal([TestLooks.Create(), null], versions.Select(v => v.Appearance));
        Assert.Equal((2, 2), (versions.Count, (await reading.Projects.SingleAsync(p => p.Id == project.Id)).Revision));

        async Task<int> ResetAsync()
        {
            await using var context = database.CreateContext();
            var mapper = new MapperConfiguration(c => c.AddMaps(typeof(ProjectProfile).Assembly), NullLoggerFactory.Instance).CreateMapper();
            var service = new ProjectService(
                new ProjectRepository(context), new GenerationRunRepository(context), new AppearanceCatalog(), mapper,
                NullLogger<ProjectService>.Instance);
            var dto = new AddAppearanceVersionDto { SourceVersionNumber = 1, Revision = 1, Appearance = null };
            return (await service.AddAppearanceVersionAsync(project.Id, new ProjectAccess(user.Id, null), dto, CancellationToken.None)).Code;
        }
    }

    // InMemory сравнивает строки сам, а здесь регистр кириллицы меняет lower() в PostgreSQL
    [PostgresFact]
    public async Task GetPage_CyrillicTitleFilter_IgnoresCaseAndOtherOwners()
    {
        // Arrange
        var owner = new AppUser();
        var other = new AppUser();
        await SaveAsync(owner, other,
            CreateOwned(owner, "Мой ДОМ", 1), CreateOwned(owner, "Домик 100%", 2), CreateOwned(owner, "Студия", 3), CreateOwned(other, "Дом", 4));
        await using var context = database.CreateContext();
        var repository = new ProjectRepository(context);

        // Act
        var page = await repository.GetPageAsync(owner.Id, new ProjectQuery { Title = "дом", PageSize = 1 }, CancellationToken.None);
        var percent = await repository.GetPageAsync(owner.Id, new ProjectQuery { Title = "%" }, CancellationToken.None);

        // Assert
        Assert.Equal((2, 2), (page.TotalRecords, page.TotalPages));
        Assert.Equal("Домик 100%", Assert.Single(page.Data!).Title);
        Assert.Equal("Домик 100%", Assert.Single(percent.Data!).Title);

        static Project CreateOwned(AppUser user, string title, int minute)
        {
            var project = CreateProject();
            project.OwnerId = user.Id;
            project.Title = title;
            project.UpdatedAt = DateTime.UtcNow.AddMinutes(minute);
            return project;
        }
    }

    // ПТ-21, если двое забирают черновик одновременно
    [PostgresFact]
    public async Task TrySave_TwoClaimsAtOnce_KeepsFirstOwner()
    {
        // Arrange
        var project = CreateProject();
        project.DraftKeyHash = "hash";
        var (firstUser, secondUser) = (new AppUser(), new AppUser());
        await SaveAsync(project, firstUser, secondUser);
        await using var firstContext = database.CreateContext();
        await using var secondContext = database.CreateContext();
        var first = await ClaimAsync(firstContext, firstUser);
        var second = await ClaimAsync(secondContext, secondUser);

        // Act
        var firstSaved = await first.TrySaveAsync(CancellationToken.None);
        var secondSaved = await second.TrySaveAsync(CancellationToken.None);

        // Assert
        Assert.Equal((true, false), (firstSaved, secondSaved));
        await using var context = database.CreateContext();
        var saved = await context.Projects.SingleAsync(p => p.Id == project.Id);
        Assert.Equal((firstUser.Id, null), (saved.OwnerId, saved.DraftKeyHash));

        async Task<ProjectRepository> ClaimAsync(AppDbContext context, AppUser user)
        {
            var repository = new ProjectRepository(context);
            var copy = (await repository.FindAsync(project.Id, CancellationToken.None))!;
            copy.OwnerId = user.Id;
            copy.DraftKeyHash = null;
            copy.Revision++;
            return repository;
        }
    }

    // CleanupRunsJob: ExecuteDelete есть только у настоящей базы
    [PostgresFact]
    public async Task DeleteUnused_OldRuns_KeepsNewAndReferenced()
    {
        // Arrange
        var limit = DateTime.UtcNow.AddDays(-7);
        var old = TestRuns.Create(GenerationRunStatus.Success, 1, limit.AddMinutes(-1));
        var used = TestRuns.Create(GenerationRunStatus.Success, 1, limit.AddDays(-30));
        var recent = TestRuns.Create(GenerationRunStatus.Success, 1, limit.AddMinutes(1));
        var project = CreateProject();
        project.Versions[0].Run = used;
        await SaveAsync(old, recent, project);
        await using var context = database.CreateContext();

        // Act
        var deleted = await new GenerationRunRepository(context).DeleteUnusedAsync(limit, CancellationToken.None);

        // Assert
        Assert.Equal(1, deleted);
        var ids = await context.GenerationRuns.Select(r => r.Id).ToListAsync();
        Assert.DoesNotContain(old.Id, ids);
        Assert.Contains(used.Id, ids);
        Assert.Contains(recent.Id, ids);
    }

    // CleanupDraftsJob: проект с владельцем не удаляется, сколько бы его ни меняли
    [PostgresFact]
    public async Task DeleteDrafts_OldProjects_KeepsRecentAndOwned()
    {
        // Arrange
        var limit = DateTime.UtcNow.AddDays(-30);
        var user = new AppUser { UserName = "drafts@homevision.test", Email = "drafts@homevision.test", FullName = "Автор" };
        var old = CreateProject();
        var recent = CreateProject();
        var owned = CreateProject();
        (old.CreatedAt, old.UpdatedAt) = (limit.AddDays(-60), limit.AddMinutes(-1));
        (recent.CreatedAt, recent.UpdatedAt) = (limit.AddDays(-60), limit.AddMinutes(1));    // создан давно, но изменён недавно
        (owned.OwnerId, owned.UpdatedAt) = (user.Id, limit.AddDays(-60));
        await SaveAsync(user, old, recent, owned);
        await using var context = database.CreateContext();

        // Act
        var deleted = await new ProjectRepository(context).DeleteDraftsAsync(limit, CancellationToken.None);

        // Assert
        Assert.Equal(1, deleted);
        var ids = await context.Projects.Select(p => p.Id).ToListAsync();
        Assert.DoesNotContain(old.Id, ids);
        Assert.Contains(recent.Id, ids);
        Assert.Contains(owned.Id, ids);
        Assert.False(await context.ProjectVersions.AnyAsync(v => v.ProjectId == old.Id));
    }

    // Ф-04: группировка и среднее выполняются запросом SQL
    [PostgresFact]
    public async Task CreateReport_Twice_KeepsOneRow()
    {
        // Arrange
        var date = new DateOnly(2020, 1, 2);
        var noon = date.ToDateTime(new TimeOnly(12, 0), DateTimeKind.Utc);
        await SaveAsync(TestRuns.Create(GenerationRunStatus.Success, 100, noon), TestRuns.Create(GenerationRunStatus.Conflict, 301, noon));
        await using var context = database.CreateContext();
        var service = new UsageReportService(context);

        // Act
        await service.CreateAsync(date, CancellationToken.None);
        await service.CreateAsync(date, CancellationToken.None);

        // Assert
        var report = await context.UsageReports.SingleAsync(r => r.Date == date);
        Assert.Equal((2, 1, 1, 0, 200L), (report.Runs, report.Succeeded, report.Conflicts, report.NotFound, report.AverageDurationMs));
    }

    private async Task SaveAsync(params object[] entities)
    {
        await using var context = database.CreateContext();
        context.AddRange(entities);
        await context.SaveChangesAsync();
    }

    private static Project CreateProject() => new()
    {
        Id = Guid.NewGuid(),
        Title = "Контрольная квартира",
        CurrentVersionNumber = 1,
        Revision = 1,
        UpdatedAt = DateTime.UtcNow,
        Versions = [CreateVersion(number: 1)]
    };

    private static ProjectVersion CreateVersion(int number) => new()
    {
        Brief = CreateBrief(),
        Number = number,
        Plan = ControlApartment.Create(),
        SchemaVersion = 1
    };

    private static GenerationRun CreateRun() => new()
    {
        Brief = CreateBrief(),
        Settings = new GenerationSettings { MaxAttempts = 77 },
        Seed = long.MinValue,
        Variants = [ControlApartment.Create()],
        Conflicts = [new Conflict("code", "Текст", ["rooms"], RequiredMm2: 5)],
        Rejections = [new Rejection("П-04", 12)]
    };

    private static Brief CreateBrief() => new(
        PlanMode.Apartment, 10_000, 6_500, IsAssumed: true, Side.South, [Side.North, Side.West],
        [new RoomRequest("bedroom", "Спальня", 2, 15_000_000, true, 10_000_000, 2500, true, true)]);
}
