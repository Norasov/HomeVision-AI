using HomeVision.Domain.Entities;
using HomeVision.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HomeVision.Infrastructure.Data.Configurations;

public class AuthorProfileConfiguration : IEntityTypeConfiguration<AuthorProfile>
{
    public void Configure(EntityTypeBuilder<AuthorProfile> entity)
    {
        entity.ToTable("author_profiles");
        entity.HasKey(x => x.Id);

        // Связь 1–1 сама создаёт уникальный индекс по user_id
        entity.HasOne<AppUser>()
              .WithOne()
              .HasForeignKey<AuthorProfile>(x => x.UserId)
              .OnDelete(DeleteBehavior.Cascade);
    }
}
