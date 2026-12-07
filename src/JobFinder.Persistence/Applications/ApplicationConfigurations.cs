using JobFinder.Persistence.Profiles;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace JobFinder.Persistence.Applications;

internal sealed class ApplicationConfiguration : IEntityTypeConfiguration<Application>
{
    public void Configure(EntityTypeBuilder<Application> builder)
    {
        builder.ToTable("applications");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(a => a.Origin).HasColumnName("origin").HasConversion<string>().HasMaxLength(20);
        builder.Property(a => a.GroupId).HasColumnName("group_id");
        builder.Property(a => a.SourceId).HasColumnName("source_id").HasMaxLength(100);
        builder.Property(a => a.SourceName).HasColumnName("source_name").HasMaxLength(200);
        // Sin largo máximo: el enlace de una fuente se guarda tal cual (JOB-008), aunque traiga parámetros largos.
        builder.Property(a => a.ApplyUrl).HasColumnName("apply_url");
        builder.Property(a => a.Title).HasColumnName("title").HasMaxLength(300).IsRequired();
        builder.Property(a => a.Company).HasColumnName("company").HasMaxLength(300).IsRequired();
        builder.Property(a => a.ProfileId).HasColumnName("profile_id");
        builder.Property(a => a.ProfileVersion).HasColumnName("profile_version");
        builder.Property(a => a.CvLabel).HasColumnName("cv_label").HasMaxLength(200);
        builder.Property(a => a.AppliedAt).HasColumnName("applied_at");
        builder.Property(a => a.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20);
        builder.Property(a => a.LastActivityAt).HasColumnName("last_activity_at");
        builder.Property(a => a.ArchivedAt).HasColumnName("archived_at");
        builder.Property(a => a.Snapshot).HasColumnName("snapshot").HasColumnType("jsonb");
        builder.Property(a => a.CreatedAt).HasColumnName("created_at");
        builder.Property(a => a.Version).IsRowVersion();

        // APP-001: una postulación por grupo; las manuales no tienen grupo.
        builder.HasIndex(a => a.GroupId)
            .HasDatabaseName("ux_applications_group")
            .IsUnique()
            .HasFilter("group_id IS NOT NULL");
        builder.HasIndex(a => a.LastActivityAt).HasDatabaseName("ix_applications_last_activity");

        // Apunta a (perfil, versión) como las ejecuciones (ADR-008); el perfil nunca se borra.
        builder.HasOne<SearchProfileVersion>().WithMany()
            .HasForeignKey(a => new { a.ProfileId, a.ProfileVersion })
            .OnDelete(DeleteBehavior.Restrict);
        // El historial se borra solo al eliminar la postulación (APP-006).
        builder.HasMany(a => a.Events).WithOne().HasForeignKey(e => e.ApplicationId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class ApplicationEventConfiguration : IEntityTypeConfiguration<ApplicationEvent>
{
    public void Configure(EntityTypeBuilder<ApplicationEvent> builder)
    {
        builder.ToTable("application_events");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(e => e.ApplicationId).HasColumnName("application_id");
        builder.Property(e => e.At).HasColumnName("at");
        builder.Property(e => e.Kind).HasColumnName("kind").HasConversion<string>().HasMaxLength(20);
        builder.Property(e => e.FromStatus).HasColumnName("from_status").HasConversion<string>().HasMaxLength(20);
        builder.Property(e => e.ToStatus).HasColumnName("to_status").HasConversion<string>().HasMaxLength(20);
        builder.Property(e => e.Note).HasColumnName("note").HasMaxLength(4000);
        builder.HasIndex(e => new { e.ApplicationId, e.At }).HasDatabaseName("ix_application_events_application_at");
    }
}
