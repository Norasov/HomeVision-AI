using HomeVision.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;

namespace HomeVision.Infrastructure.Tests;

/// <summary>Проверяет модель EF Core без подключения к базе: таблицы, связи и индексы из раздела 4 ТЗ.</summary>
public class ModelTests
{
    private static readonly AppDbContext Context = new(
        new DbContextOptionsBuilder<AppDbContext>().UseNpgsql("Host=unused").Options);

    private static readonly IModel Model = Context.GetService<IDesignTimeModel>().Model;

    [Theory]
    [InlineData("author_profiles", "id,user_id,display_name,bio")]
    [InlineData("room_types", "id,code,name,min_area_mm2,min_width_mm,default_area_mm2,needs_window")]
    [InlineData("generation_runs", "id,user_id,brief,settings,seed,generator_version,templates_version,status,is_interrupted,variants,conflicts,rejections,attempts,duration_ms,created_at")]
    [InlineData("projects", "id,owner_id,draft_key_hash,title,mode,current_version_number,revision,source_listing_id,created_at,updated_at")]
    [InlineData("project_versions", "id,project_id,run_id,number,brief,plan,appearance,is_derived_from_listing,schema_version,created_at")]
    [InlineData("listings", "id,author_id,project_version_id,title,description,terms,price,currency,status,plan,appearance,mode,total_area_m2,width_mm,length_mm,floors,bedrooms,has_garage,has_pool,created_at")]
    [InlineData("tags", "id,name")]
    [InlineData("listing_tags", "listings_id,tags_id")]
    [InlineData("access_requests", "listing_id,buyer_id,status,message,created_at,decided_at")]
    [InlineData("email_messages", "id,to,subject,body,is_sent,attempts,next_attempt_at,last_error,created_at,sent_at")]
    [InlineData("DataProtectionKeys", "id,friendly_name,xml")]
    [InlineData("usage_reports", "id,date,runs,succeeded,conflicts,not_found,average_duration_ms,new_projects")]
    public void Model_Table_HasColumnsFromSpecification(string table, string columns)
    {
        // Arrange
        var expected = columns.Split(',').Order();

        // Act
        var entity = FindTable(table);

        // Assert
        Assert.Equal(expected, entity.GetProperties().Select(p => p.GetColumnName()).Order());
    }

    [Fact]
    public void Model_IdentityTables_KeepOriginalNames()
    {
        // Arrange, Act
        var users = FindTable("AspNetUsers");

        // Assert
        Assert.Contains(users.GetProperties(), p => p.GetColumnName() == "NormalizedEmail");
        Assert.Contains(users.GetProperties(), p => p.GetColumnName() == "FullName");
    }

    [Theory]
    [InlineData("author_profiles", "user_id", "AspNetUsers", DeleteBehavior.Cascade)]
    [InlineData("projects", "owner_id", "AspNetUsers", DeleteBehavior.Restrict)]
    [InlineData("project_versions", "project_id", "projects", DeleteBehavior.Cascade)]
    [InlineData("project_versions", "run_id", "generation_runs", DeleteBehavior.SetNull)]
    [InlineData("listings", "project_version_id", "project_versions", DeleteBehavior.SetNull)]
    [InlineData("listings", "author_id", "AspNetUsers", DeleteBehavior.Restrict)]
    [InlineData("projects", "source_listing_id", "listings", DeleteBehavior.Restrict)]
    [InlineData("access_requests", "listing_id", "listings", DeleteBehavior.Cascade)]
    [InlineData("access_requests", "buyer_id", "AspNetUsers", DeleteBehavior.Restrict)]
    public void Model_Relationship_HasDeleteBehavior(
        string table, string column, string principalTable, DeleteBehavior expected)
    {
        // Arrange
        var entity = FindTable(table);

        // Act
        var foreignKey = Assert.Single(entity.GetForeignKeys(),
            f => f.Properties.Select(p => p.GetColumnName()).SequenceEqual([column]));

        // Assert
        Assert.Equal(principalTable, foreignKey.PrincipalEntityType.GetTableName());
        Assert.Equal(expected, foreignKey.DeleteBehavior);
    }

    [Theory]
    [InlineData("room_types", "code", true)]
    [InlineData("tags", "name", true)]
    [InlineData("author_profiles", "user_id", true)]
    [InlineData("project_versions", "project_id,number", true)]
    [InlineData("usage_reports", "date", true)]
    [InlineData("projects", "owner_id,updated_at", false)]
    [InlineData("listings", "status,mode,total_area_m2", false)]
    [InlineData("email_messages", "is_sent,next_attempt_at", false)]
    public void Model_Index_ExistsWithUniqueness(string table, string columns, bool isUnique)
    {
        // Arrange
        var entity = FindTable(table);

        // Act
        var index = Assert.Single(entity.GetIndexes(),
            i => string.Join(',', i.Properties.Select(p => p.GetColumnName())) == columns);

        // Assert
        Assert.Equal(isUnique, index.IsUnique);
    }

    [Theory]
    [InlineData("generation_runs", "brief", "jsonb")]
    [InlineData("generation_runs", "settings", "jsonb")]
    [InlineData("generation_runs", "variants", "jsonb")]
    [InlineData("generation_runs", "conflicts", "jsonb")]
    [InlineData("generation_runs", "rejections", "jsonb")]
    [InlineData("project_versions", "brief", "jsonb")]
    [InlineData("project_versions", "plan", "jsonb")]
    [InlineData("listings", "plan", "jsonb")]
    [InlineData("project_versions", "appearance", "jsonb")]
    [InlineData("listings", "appearance", "jsonb")]
    [InlineData("listings", "price", "numeric(18,2)")]
    [InlineData("listings", "total_area_m2", "numeric(8,2)")]
    [InlineData("listings", "status", "text")]
    [InlineData("projects", "mode", "text")]
    public void Model_Column_HasType(string table, string column, string expected)
    {
        // Arrange, Act
        var property = FindTable(table).GetProperties().Single(p => p.GetColumnName() == column);

        // Assert
        Assert.Equal(expected, property.GetColumnType());
    }

    [Fact]
    public void Model_CreatedAt_IsFilledByDatabase()
    {
        // Arrange, Act
        var columns = Model.GetEntityTypes().SelectMany(e => e.GetProperties()).Where(p => p.Name == "CreatedAt").ToList();

        // Assert
        Assert.Equal(7, columns.Count);
        Assert.All(columns, p => Assert.Equal("now()", p.GetDefaultValueSql()));
    }

    [Fact]
    public void Model_ProjectRevision_IsConcurrencyToken()
    {
        // Arrange, Act
        var revision = FindTable("projects").GetProperties().Single(p => p.GetColumnName() == "revision");

        // Assert
        Assert.True(revision.IsConcurrencyToken);
    }

    [Fact]
    public void Model_AccessRequestKey_IsListingAndBuyer()
    {
        // Arrange, Act
        var key = FindTable("access_requests").FindPrimaryKey()!;

        // Assert
        Assert.Equal(["listing_id", "buyer_id"], key.Properties.Select(p => p.GetColumnName()));
    }

    [Fact]
    public void Migrations_CompareWithModel_AreUpToDate()
    {
        // Arrange, Act
        var hasChanges = Context.Database.HasPendingModelChanges();

        // Assert
        Assert.False(hasChanges);
    }

    private static IEntityType FindTable(string table) =>
        Assert.Single(Model.GetEntityTypes(), e => e.GetTableName() == table);
}
