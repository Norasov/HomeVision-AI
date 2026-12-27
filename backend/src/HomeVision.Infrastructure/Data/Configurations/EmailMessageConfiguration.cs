using HomeVision.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HomeVision.Infrastructure.Data.Configurations;

public class EmailMessageConfiguration : IEntityTypeConfiguration<EmailMessage>
{
    public void Configure(EntityTypeBuilder<EmailMessage> entity)
    {
        entity.ToTable("email_messages");
        entity.HasKey(x => x.Id);
        entity.HasIndex(x => new { x.IsSent, x.NextAttemptAt });
        entity.Property(x => x.CreatedAt).HasDefaultValueSql("now()");
    }
}
