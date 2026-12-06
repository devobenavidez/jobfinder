using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace JobFinder.Persistence;

/// <summary>
/// Usado solo por dotnet-ef (migraciones). Por defecto apunta al Postgres de docker-compose;
/// JOBFINDER_CONNECTION permite apuntar a otro.
/// </summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<JobFinderDbContext>
{
    private const string LocalConnection = "Host=127.0.0.1;Port=5434;Database=jobfinder;Username=jobfinder";

    public JobFinderDbContext CreateDbContext(string[] args)
    {
        string connectionString = Environment.GetEnvironmentVariable("JOBFINDER_CONNECTION") ?? LocalConnection;

        DbContextOptions<JobFinderDbContext> options = new DbContextOptionsBuilder<JobFinderDbContext>()
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history"))
            .Options;

        return new JobFinderDbContext(options);
    }
}
