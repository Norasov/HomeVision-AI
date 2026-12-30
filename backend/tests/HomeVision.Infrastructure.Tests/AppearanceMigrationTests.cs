using HomeVision.Application.DTOs;
using HomeVision.Domain.Entities;
using HomeVision.Domain.Planning;
using HomeVision.Infrastructure.Data;
using HomeVision.Infrastructure.Identity;
using HomeVision.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace HomeVision.Infrastructure.Tests;

/// <summary>ПТ-80: база прежней версии со своими проектами, копиями и публикацией переходит на схему с оформлением.</summary>
public class AppearanceMigrationTests
{
    private const string OldSchema = "20261229120250_ToiletAndBoiler";

    [PostgresFact]
    public async Task Migrate_OldDatabase_KeepsRowsAndMarksCopies()
    {
        // Arrange
        var connection = new NpgsqlConnectionStringBuilder(PostgresDatabase.ServerConnectionString)
        {
            Database = $"homevision_test_{Guid.NewGuid():N}"
        };
        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection.ConnectionString).Options;
        await using var context = new AppDbContext(options);
        try
        {
            await context.GetService<IMigrator>().MigrateAsync(OldSchema);
            var user = new AppUser { FullName = "Автор" };
            var (own, listingId) = (new Project { OwnerId = user.Id, Title = "Свой", CurrentVersionNumber = 2 }, Guid.NewGuid());
            context.AddRange(user, own);
            await context.SaveChangesAsync();
            await AddVersionAsync(own, 1);
            await AddVersionAsync(own, 2);
            var plan = PlanSerializer.Serialize(ControlApartment.Create());
            await context.Database.ExecuteSqlAsync($"""
                INSERT INTO listings (id, author_id, title, description, terms, price, currency, status, plan, mode, total_area_m2,
                                      width_mm, length_mm, floors, bedrooms, has_garage, has_pool)
                VALUES ({listingId}, {user.Id}, 'Дом', '', '', 0, '', 'Published', {plan}::jsonb, 'House', 65, 9700, 6700, 1, 2, false, false)
                """);
            var copy = new Project { OwnerId = user.Id, Title = "Копия", CurrentVersionNumber = 2, SourceListingId = listingId };
            context.Add(copy);
            await context.SaveChangesAsync();
            await AddVersionAsync(copy, 1);    // получена копированием
            await AddVersionAsync(copy, 2);    // свой запуск в том же проекте

            // Act
            await context.Database.MigrateAsync();

            // Assert
            var versions = await context.ProjectVersions.AsNoTracking().ToListAsync();
            Assert.Equal(4, versions.Count);
            Assert.All(versions, v => Assert.Null(v.Appearance));
            Assert.All(versions, v => PlanAssert.Equal(ControlApartment.Create(), v.Plan));
            var derived = Assert.Single(versions, v => v.IsDerivedFromListing);
            Assert.Equal((copy.Id, 1), (derived.ProjectId, derived.Number));
            var listing = (await new ListingRepository(context).FindWithAuthorAsync(listingId, CancellationToken.None))!.Listing;
            Assert.Null(listing.Appearance);
            var page = await new ListingRepository(context).GetPageAsync(new ListingQuery(), CancellationToken.None);
            Assert.Null(Assert.Single(page.Data!).StyleId);

            // Прежний сервер при откате не знает новых столбцов и всё равно может добавить версию
            await AddVersionAsync(own, 3);
            Assert.False((await context.ProjectVersions.SingleAsync(v => v.ProjectId == own.Id && v.Number == 3)).IsDerivedFromListing);
        }
        finally
        {
            await context.Database.EnsureDeletedAsync();
        }

        // Столбцы прежней схемы. Через EF нельзя: модель уже новая
        Task<int> AddVersionAsync(Project project, int number) => context.Database.ExecuteSqlAsync($"""
            INSERT INTO project_versions (id, project_id, number, plan, schema_version)
            VALUES (gen_random_uuid(), {project.Id}, {number}, {PlanSerializer.Serialize(ControlApartment.Create())}::jsonb, 1)
            """);
    }
}
