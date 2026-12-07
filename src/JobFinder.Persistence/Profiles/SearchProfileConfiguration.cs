using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace JobFinder.Persistence.Profiles;

internal sealed class SearchProfileConfiguration : IEntityTypeConfiguration<SearchProfile>
{
    public void Configure(EntityTypeBuilder<SearchProfile> builder)
    {
        builder.ToTable("search_profiles");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(p => p.Name).HasColumnName("name").HasMaxLength(200).IsRequired();
        builder.Property(p => p.NameKey).HasColumnName("name_key").HasMaxLength(200).IsRequired();
        builder.Property(p => p.CurrentVersion).HasColumnName("current_version");
        builder.Property(p => p.CreatedAt).HasColumnName("created_at");
        builder.Property(p => p.UpdatedAt).HasColumnName("updated_at");
        builder.Property(p => p.ArchivedAt).HasColumnName("archived_at");

        // PRF-004: el nombre no se repite entre los activos; los archivados pueden compartirlo.
        builder.HasIndex(p => p.NameKey)
            .HasDatabaseName("ux_search_profiles_active_name")
            .IsUnique()
            .HasFilter("archived_at IS NULL");

        builder.HasMany(p => p.Versions).WithOne().HasForeignKey(v => v.ProfileId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class SearchProfileVersionConfiguration : IEntityTypeConfiguration<SearchProfileVersion>
{
    public void Configure(EntityTypeBuilder<SearchProfileVersion> builder)
    {
        builder.ToTable("search_profile_versions");
        builder.HasKey(v => new { v.ProfileId, v.Number });
        builder.Property(v => v.ProfileId).HasColumnName("profile_id");
        builder.Property(v => v.Number).HasColumnName("number");
        builder.Property(v => v.SchemaVersion).HasColumnName("schema_version");
        builder.Property(v => v.Definition).HasColumnName("definition").HasColumnType("jsonb").IsRequired();
        builder.Property(v => v.CreatedAt).HasColumnName("created_at");
    }
}
