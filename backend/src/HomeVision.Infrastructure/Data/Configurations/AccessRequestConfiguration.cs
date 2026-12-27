using HomeVision.Domain.Entities;
using HomeVision.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HomeVision.Infrastructure.Data.Configurations;

public class AccessRequestConfiguration : IEntityTypeConfiguration<AccessRequest>
{
    public void Configure(EntityTypeBuilder<AccessRequest> entity)
    {
        entity.ToTable("access_requests");
        entity.HasKey(x => new { x.ListingId, x.BuyerId });
        entity.Property(x => x.CreatedAt).HasDefaultValueSql("now()");

        entity.HasOne(x => x.Listing)
              .WithMany(l => l.AccessRequests)
              .HasForeignKey(x => x.ListingId)
              .OnDelete(DeleteBehavior.Cascade);

        entity.HasOne<AppUser>()
              .WithMany()
              .HasForeignKey(x => x.BuyerId)
              .OnDelete(DeleteBehavior.Restrict);
    }
}
