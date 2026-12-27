using HomeVision.Domain.Entities;
using HomeVision.Domain.Planning;
using HomeVision.Infrastructure.Data;
using HomeVision.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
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
        Assert.Equal(12, count);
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
        project.Versions[0].Run = new GenerationRun { Id = Guid.NewGuid() };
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
        UpdatedAt = DateTime.UtcNow,
        Versions = [CreateVersion(number: 1)]
    };

    private static ProjectVersion CreateVersion(int number) => new()
    {
        Id = Guid.NewGuid(),
        Number = number,
        Plan = ControlApartment.Create(),
        SchemaVersion = 1
    };
}
