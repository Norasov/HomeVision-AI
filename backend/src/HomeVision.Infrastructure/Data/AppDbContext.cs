using System.Text.RegularExpressions;
using HomeVision.Domain.Entities;
using HomeVision.Domain.Planning;
using HomeVision.Infrastructure.Identity;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace HomeVision.Infrastructure.Data;

public partial class AppDbContext(DbContextOptions<AppDbContext> options) : IdentityDbContext<AppUser>(options), IDataProtectionKeyContext
{
    public DbSet<AuthorProfile> AuthorProfiles => Set<AuthorProfile>();
    public DbSet<RoomType> RoomTypes => Set<RoomType>();
    public DbSet<GenerationRun> GenerationRuns => Set<GenerationRun>();
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<ProjectVersion> ProjectVersions => Set<ProjectVersion>();
    public DbSet<Listing> Listings => Set<Listing>();
    public DbSet<Tag> Tags => Set<Tag>();
    public DbSet<AccessRequest> AccessRequests => Set<AccessRequest>();
    public DbSet<EmailMessage> EmailMessages => Set<EmailMessage>();
    public DbSet<UsageReport> UsageReports => Set<UsageReport>();
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Перечисления хранятся словами: их видно в базе, и порядок значений можно менять
        configurationBuilder.Properties<Enum>().HaveConversion<string>();
        ConfigureJson<Plan>();
        ConfigureJson<Brief>();
        ConfigureJson<Appearance>();
        ConfigureJson<GenerationSettings>();
        ConfigureJson<IReadOnlyList<Plan>>();
        ConfigureJson<IReadOnlyList<Conflict>>();
        ConfigureJson<IReadOnlyList<Rejection>>();

        void ConfigureJson<T>() =>
            configurationBuilder.Properties<T>().HaveConversion<JsonColumnConverter<T>>().HaveColumnType("jsonb");
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        // Столбцы в snake_case (БД-04). Стандартные таблицы Identity остаются как есть
        foreach (var entity in builder.Model.GetEntityTypes().Where(e => !e.GetTableName()!.StartsWith("AspNet")))
        {
            foreach (var property in entity.GetProperties())
                property.SetColumnName(WordStart().Replace(property.Name, "_$0").ToLowerInvariant());
        }
    }

    /// <summary>Заглавная буква после строчной или цифры — начало нового слова.</summary>
    [GeneratedRegex("(?<=[a-z0-9])[A-Z]")]
    private static partial Regex WordStart();
}
