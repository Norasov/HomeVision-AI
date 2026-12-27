using HomeVision.Domain.Entities;
using HomeVision.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HomeVision.Infrastructure.Data.Configurations;

public class ListingConfiguration : IEntityTypeConfiguration<Listing>
{
    public void Configure(EntityTypeBuilder<Listing> entity)
    {
        entity.ToTable("listings");
        entity.HasKey(x => x.Id);
        entity.HasIndex(x => new { x.Status, x.Mode, x.TotalAreaM2 });
        entity.Property(x => x.Status).IsConcurrencyToken();    // снятую публикацию не вернёт запрос, прочитавший её раньше
        entity.Property(x => x.Price).HasPrecision(18, 2);
        entity.Property(x => x.TotalAreaM2).HasPrecision(8, 2);
        entity.Property(x => x.CreatedAt).HasDefaultValueSql("now()");

        entity.HasOne<AppUser>()
              .WithMany()
              .HasForeignKey(x => x.AuthorId)
              .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne(x => x.ProjectVersion)
              .WithMany()
              .HasForeignKey(x => x.ProjectVersionId)
              .OnDelete(DeleteBehavior.SetNull);

        entity.HasMany(x => x.Tags)
              .WithMany(t => t.Listings)
              .UsingEntity(join => join.ToTable("listing_tags"));
    }
}
