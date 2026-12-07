using JobFinder.Persistence.Sources;
using JobFinder.Sources.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace JobFinder.Persistence;

public static class PersistenceServiceCollectionExtensions
{
    public static IServiceCollection AddJobFinderPersistence(this IServiceCollection services, string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        services.AddDbContext<JobFinderDbContext>(options => options.UseNpgsql(
            connectionString,
            npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history")));

        // El limitador de fuentes guarda su estado aquí (SRC-013, ADR-009). Replace: gana sobre el de
        // memoria que pone AddJobSources, se registren en el orden que sea.
        services.Replace(ServiceDescriptor.Singleton<ISourceRateLimitStore, DatabaseSourceRateLimitStore>());

        return services;
    }
}
