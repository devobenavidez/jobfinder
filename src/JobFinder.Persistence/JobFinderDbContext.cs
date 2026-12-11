using JobFinder.Persistence.AgentBridge;
using JobFinder.Persistence.Applications;
using JobFinder.Persistence.Jobs;
using JobFinder.Persistence.Profiles;
using JobFinder.Persistence.Sources;
using Microsoft.EntityFrameworkCore;

namespace JobFinder.Persistence;

/// <summary>
/// Contexto único de la aplicación (docs/architecture.md §5). Las entidades llegan con cada
/// feature; sus configuraciones se descubren desde este ensamblado.
/// </summary>
public sealed class JobFinderDbContext(DbContextOptions<JobFinderDbContext> options) : DbContext(options)
{
    public DbSet<SearchProfile> SearchProfiles => Set<SearchProfile>();

    public DbSet<SearchProfileVersion> SearchProfileVersions => Set<SearchProfileVersion>();

    public DbSet<SourceRateLimit> SourceRateLimits => Set<SourceRateLimit>();

    public DbSet<StoredPosting> JobPostings => Set<StoredPosting>();

    public DbSet<PostingIdentity> PostingIdentities => Set<PostingIdentity>();

    public DbSet<SourceResponse> SourceResponses => Set<SourceResponse>();

    public DbSet<SearchRun> SearchRuns => Set<SearchRun>();

    public DbSet<SearchRunResult> SearchRunResults => Set<SearchRunResult>();

    public DbSet<ProfileSeenGroup> ProfileSeenGroups => Set<ProfileSeenGroup>();

    public DbSet<BlockedCompany> BlockedCompanies => Set<BlockedCompany>();

    public DbSet<HiddenGroup> HiddenGroups => Set<HiddenGroup>();

    public DbSet<SourceStatusPass> SourceStatusPasses => Set<SourceStatusPass>();

    public DbSet<Application> Applications => Set<Application>();

    public DbSet<ApplicationEvent> ApplicationEvents => Set<ApplicationEvent>();

    public DbSet<AgentAnalysis> AgentAnalyses => Set<AgentAnalysis>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(JobFinderDbContext).Assembly);
    }
}
