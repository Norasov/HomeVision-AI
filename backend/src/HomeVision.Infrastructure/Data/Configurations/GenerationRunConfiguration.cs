using HomeVision.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HomeVision.Infrastructure.Data.Configurations;

public class GenerationRunConfiguration : IEntityTypeConfiguration<GenerationRun>
{
    public void Configure(EntityTypeBuilder<GenerationRun> entity)
    {
        entity.ToTable("generation_runs");
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Brief).HasColumnType("jsonb");
        entity.Property(x => x.Settings).HasColumnType("jsonb");
        entity.Property(x => x.Variants).HasColumnType("jsonb");
        entity.Property(x => x.Conflicts).HasColumnType("jsonb");
        entity.Property(x => x.Rejections).HasColumnType("jsonb");
        entity.Property(x => x.CreatedAt).HasDefaultValueSql("now()");
    }
}
