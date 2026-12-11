using JobFinder.Persistence.Profiles;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace JobFinder.Persistence.AgentBridge;

internal sealed class AgentAnalysisConfiguration : IEntityTypeConfiguration<AgentAnalysis>
{
    public void Configure(EntityTypeBuilder<AgentAnalysis> builder)
    {
        builder.ToTable("agent_analyses");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(a => a.GroupId).HasColumnName("group_id");
        builder.Property(a => a.ProfileId).HasColumnName("profile_id");
        builder.Property(a => a.ProfileVersion).HasColumnName("profile_version");
        builder.Property(a => a.TemplateVersion).HasColumnName("template_version").HasMaxLength(20).IsRequired();
        builder.Property(a => a.PromptSha256).HasColumnName("prompt_sha256").HasMaxLength(64).IsFixedLength().IsRequired();
        builder.Property(a => a.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20);
        builder.Property(a => a.ResultJson).HasColumnName("result_json").HasColumnType("jsonb");
        builder.Property(a => a.RejectedReason).HasColumnName("rejected_reason");
        builder.Property(a => a.RequestedAt).HasColumnName("requested_at");
        builder.Property(a => a.CompletedAt).HasColumnName("completed_at");
        builder.Property(a => a.Version).IsRowVersion();

        // AGT-005: un análisis por (grupo, perfil-versión, plantilla-versión).
        builder.HasIndex(a => new { a.GroupId, a.ProfileId, a.ProfileVersion, a.TemplateVersion })
            .HasDatabaseName("ux_agent_analyses_combination")
            .IsUnique();

        // Perfil nunca se borra; alineado con Applications (ApplicationConfiguration).
        builder.HasOne<SearchProfileVersion>().WithMany()
            .HasForeignKey(a => new { a.ProfileId, a.ProfileVersion })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
