using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace JobFinder.Persistence.Sources;

internal sealed class SourceRateLimitConfiguration : IEntityTypeConfiguration<SourceRateLimit>
{
    public void Configure(EntityTypeBuilder<SourceRateLimit> builder)
    {
        builder.ToTable("source_rate_limits");
        builder.HasKey(r => r.SourceId);
        builder.Property(r => r.SourceId).HasColumnName("source_id").HasMaxLength(100);
        builder.Property(r => r.WindowStart).HasColumnName("window_start");
        builder.Property(r => r.Used).HasColumnName("used");
        builder.Property(r => r.BlockedUntil).HasColumnName("blocked_until");
    }
}
