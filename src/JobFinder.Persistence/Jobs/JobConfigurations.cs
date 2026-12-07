using JobFinder.Persistence.Profiles;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace JobFinder.Persistence.Jobs;

internal sealed class StoredPostingConfiguration : IEntityTypeConfiguration<StoredPosting>
{
    public void Configure(EntityTypeBuilder<StoredPosting> builder)
    {
        builder.ToTable("job_postings");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(p => p.SourceId).HasColumnName("source_id").HasMaxLength(100).IsRequired();
        builder.Property(p => p.ExternalId).HasColumnName("external_id").HasMaxLength(500).IsRequired();
        builder.Property(p => p.GroupId).HasColumnName("group_id");
        builder.Property(p => p.NormalizedApplyUrl).HasColumnName("normalized_apply_url").IsRequired();
        builder.Property(p => p.CompanyTitleKey).HasColumnName("company_title_key").IsRequired();
        builder.Property(p => p.PublishedAt).HasColumnName("published_at");
        builder.Property(p => p.Data).HasColumnName("data").HasColumnType("jsonb").IsRequired();
        builder.Property(p => p.FirstSeenAt).HasColumnName("first_seen_at");
        builder.Property(p => p.LastConfirmedAt).HasColumnName("last_confirmed_at");

        builder.HasIndex(p => new { p.SourceId, p.ExternalId }).IsUnique().HasDatabaseName("ux_job_postings_source_external");
        builder.HasIndex(p => p.GroupId).HasDatabaseName("ix_job_postings_group");
        builder.HasIndex(p => p.NormalizedApplyUrl).HasDatabaseName("ix_job_postings_apply_url");
        builder.HasIndex(p => p.CompanyTitleKey).HasDatabaseName("ix_job_postings_company_title");
        builder.HasIndex(p => new { p.SourceId, p.LastConfirmedAt }).HasDatabaseName("ix_job_postings_source_confirmed");
    }
}

internal sealed class PostingIdentityConfiguration : IEntityTypeConfiguration<PostingIdentity>
{
    public void Configure(EntityTypeBuilder<PostingIdentity> builder)
    {
        builder.ToTable("posting_identities");
        builder.HasKey(p => new { p.SourceId, p.ExternalId });
        builder.Property(p => p.SourceId).HasColumnName("source_id").HasMaxLength(100);
        builder.Property(p => p.ExternalId).HasColumnName("external_id").HasMaxLength(500);
        builder.Property(p => p.GroupId).HasColumnName("group_id");
    }
}

internal sealed class SourceResponseConfiguration : IEntityTypeConfiguration<SourceResponse>
{
    public void Configure(EntityTypeBuilder<SourceResponse> builder)
    {
        builder.ToTable("source_responses");
        builder.HasKey(r => new { r.SourceId, r.QueryHash });
        builder.Property(r => r.SourceId).HasColumnName("source_id").HasMaxLength(100);
        builder.Property(r => r.QueryHash).HasColumnName("query_hash").HasMaxLength(64);
        builder.Property(r => r.FetchedAt).HasColumnName("fetched_at");
        builder.Property(r => r.Postings).HasColumnName("postings").HasColumnType("jsonb").IsRequired();
    }
}

internal sealed class SearchRunConfiguration : IEntityTypeConfiguration<SearchRun>
{
    public void Configure(EntityTypeBuilder<SearchRun> builder)
    {
        builder.ToTable("search_runs");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(r => r.ProfileId).HasColumnName("profile_id");
        builder.Property(r => r.ProfileVersion).HasColumnName("profile_version");
        builder.Property(r => r.StartedAt).HasColumnName("started_at");
        builder.Property(r => r.FinishedAt).HasColumnName("finished_at");
        builder.Property(r => r.Sources).HasColumnName("sources").HasColumnType("jsonb").IsRequired();

        builder.HasIndex(r => new { r.ProfileId, r.StartedAt }).HasDatabaseName("ix_search_runs_profile_started");
        // La ejecución apunta a (perfil, versión) (ADR-008).
        builder.HasOne<SearchProfileVersion>().WithMany()
            .HasForeignKey(r => new { r.ProfileId, r.ProfileVersion })
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(r => r.Results).WithOne().HasForeignKey(x => x.RunId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class SearchRunResultConfiguration : IEntityTypeConfiguration<SearchRunResult>
{
    public void Configure(EntityTypeBuilder<SearchRunResult> builder)
    {
        builder.ToTable("search_run_results");
        builder.HasKey(r => new { r.RunId, r.GroupId });
        builder.Property(r => r.RunId).HasColumnName("run_id");
        builder.Property(r => r.GroupId).HasColumnName("group_id");
        builder.Property(r => r.PostingIds).HasColumnName("posting_ids");
        builder.Property(r => r.Snapshot).HasColumnName("snapshot").HasColumnType("jsonb").HasDefaultValueSql("'{}'::jsonb").IsRequired();
        builder.Property(r => r.Score).HasColumnName("score");
        builder.Property(r => r.Factors).HasColumnName("factors").HasColumnType("jsonb").IsRequired();
        builder.Property(r => r.EligibilityConfirmed).HasColumnName("eligibility_confirmed");
        builder.Property(r => r.IsNew).HasColumnName("is_new");
    }
}

internal sealed class ProfileSeenGroupConfiguration : IEntityTypeConfiguration<ProfileSeenGroup>
{
    public void Configure(EntityTypeBuilder<ProfileSeenGroup> builder)
    {
        builder.ToTable("profile_seen_groups");
        builder.HasKey(s => new { s.ProfileId, s.GroupId });
        builder.Property(s => s.ProfileId).HasColumnName("profile_id");
        builder.Property(s => s.GroupId).HasColumnName("group_id");
        builder.Property(s => s.FirstSeenAt).HasColumnName("first_seen_at");
        builder.HasOne<SearchProfile>().WithMany().HasForeignKey(s => s.ProfileId).OnDelete(DeleteBehavior.Restrict);
    }
}
