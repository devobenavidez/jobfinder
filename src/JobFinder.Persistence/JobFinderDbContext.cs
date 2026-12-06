using Microsoft.EntityFrameworkCore;

namespace JobFinder.Persistence;

/// <summary>
/// Contexto único de la aplicación (docs/architecture.md §5). Las entidades llegan con cada
/// feature; sus configuraciones se descubren desde este ensamblado.
/// </summary>
public sealed class JobFinderDbContext(DbContextOptions<JobFinderDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(JobFinderDbContext).Assembly);
    }
}
