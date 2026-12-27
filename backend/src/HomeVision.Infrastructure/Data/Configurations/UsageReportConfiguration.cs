using HomeVision.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HomeVision.Infrastructure.Data.Configurations;

public class UsageReportConfiguration : IEntityTypeConfiguration<UsageReport>
{
    public void Configure(EntityTypeBuilder<UsageReport> entity)
    {
        entity.ToTable("usage_reports");
        entity.HasKey(x => x.Id);
        entity.HasIndex(x => x.Date).IsUnique();
    }
}
