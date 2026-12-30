using HomeVision.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HomeVision.Infrastructure.Data.Configurations;

public class ProjectVersionConfiguration : IEntityTypeConfiguration<ProjectVersion>
{
    public void Configure(EntityTypeBuilder<ProjectVersion> entity)
    {
        entity.ToTable("project_versions");
        entity.HasKey(x => x.Id);
        entity.HasIndex(x => new { x.ProjectId, x.Number }).IsUnique();
        entity.Property(x => x.CreatedAt).HasDefaultValueSql("now()");
        entity.Property(x => x.IsDerivedFromListing).HasDefaultValue(false);    // старый сервер при откате этот столбец не заполнит

        entity.HasOne(x => x.Project)
              .WithMany(p => p.Versions)
              .HasForeignKey(x => x.ProjectId)
              .OnDelete(DeleteBehavior.Cascade);

        entity.HasOne(x => x.Run)
              .WithMany()
              .HasForeignKey(x => x.RunId)
              .OnDelete(DeleteBehavior.SetNull);
    }
}
