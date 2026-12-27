using HomeVision.Domain.Entities;
using HomeVision.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HomeVision.Infrastructure.Data.Configurations;

public class ProjectConfiguration : IEntityTypeConfiguration<Project>
{
    public void Configure(EntityTypeBuilder<Project> entity)
    {
        entity.ToTable("projects");
        entity.HasKey(x => x.Id);
        entity.HasIndex(x => new { x.OwnerId, x.UpdatedAt });
        entity.Property(x => x.Revision).IsConcurrencyToken();
        entity.Property(x => x.CreatedAt).HasDefaultValueSql("now()");

        entity.HasOne<AppUser>()
              .WithMany()
              .HasForeignKey(x => x.OwnerId)
              .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne(x => x.SourceListing)
              .WithMany()
              .HasForeignKey(x => x.SourceListingId)
              .OnDelete(DeleteBehavior.Restrict);
    }
}
