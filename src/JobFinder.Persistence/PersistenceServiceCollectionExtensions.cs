using JobFinder.Persistence.Sources;
using JobFinder.Sources.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace JobFinder.Persistence;

public static class PersistenceServiceCollectionExtensions
{
    public static IServiceCollection AddJobFinderPersistence(this IServiceCollection services, string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        services.AddDbContext<JobFinderDbContext>(options => options.UseNpgsql(
            connectionString,
            npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history")));

        // El limitador de fuentes guarda su estado aquí (SRC-013, ADR-009). Se registra antes que
        // AddJobSources, que solo pone el de memoria si no hay otro.
        services.AddSingleton<ISourceRateLimitStore, DatabaseSourceRateLimitStore>();

        return services;
    }
}
