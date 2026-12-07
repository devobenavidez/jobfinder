using JobFinder.Sources.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace JobFinder.Persistence.Sources;

/// <summary>
/// Estado del limitador en Postgres (SRC-013, ADR-009). Singleton: cada operación abre su propio
/// contexto, porque el limitador vive en la canalización HTTP, fuera de la petición.
/// </summary>
internal sealed class DatabaseSourceRateLimitStore(IServiceScopeFactory scopes) : ISourceRateLimitStore
{
    public async Task<IReadOnlyList<SourceRateLimitState>> LoadAllAsync(CancellationToken cancellationToken)
    {
        using IServiceScope scope = scopes.CreateScope();
        JobFinderDbContext db = scope.ServiceProvider.GetRequiredService<JobFinderDbContext>();
        return await db.SourceRateLimits.AsNoTracking()
            .Select(r => new SourceRateLimitState(r.SourceId, r.WindowStart, r.Used, r.BlockedUntil))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task SaveAsync(SourceRateLimitState state, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(state);
        using IServiceScope scope = scopes.CreateScope();
        JobFinderDbContext db = scope.ServiceProvider.GetRequiredService<JobFinderDbContext>();
        SourceRateLimit? row = await db.SourceRateLimits.FindAsync([state.SourceId], cancellationToken).ConfigureAwait(false);
        if (row is null)
        {
            row = new SourceRateLimit { SourceId = state.SourceId };
            db.SourceRateLimits.Add(row);
        }

        row.WindowStart = state.WindowStart;
        row.Used = state.Used;
        row.BlockedUntil = state.BlockedUntil;
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
