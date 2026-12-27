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
        entity.Property(x => x.CreatedAt).HasDefaultValueSql("now()");
    }
}
