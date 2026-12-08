using JobFinder.Modules.Jobs.Matching;
using JobFinder.Persistence;
using JobFinder.Persistence.Jobs;
using Microsoft.EntityFrameworkCore;

namespace JobFinder.Modules.Jobs;

/// <summary>Cuándo una oferta guardada está cerrada (JOB-016, ADR-011). Solo con datos de la API.</summary>
internal static class Closure
{
    /// <summary>Cerrada por cualquier camino, o vencida aunque todavía no se haya marcado.</summary>
    public static bool IsClosed(StoredPosting stored, DateTimeOffset now) =>
        stored.ClosedAt is not null || (stored.ExpiresAt is { } expires && expires <= now);

    /// <summary>Marca o quita el cierre por vencimiento según el <c>ExpiresAt</c> que dio la fuente.</summary>
    public static void ApplyExpiry(StoredPosting stored, DateTimeOffset now)
    {
        bool expired = stored.ExpiresAt is { } expires && expires <= now;
        if (expired && stored.ClosedAt is null)
        {
            stored.ClosedAt = now;
            stored.ClosedBy = ClosureReason.Expired;
        }
        else if (!expired && stored.ClosedBy == ClosureReason.Expired)
        {
            stored.ClosedAt = null;
            stored.ClosedBy = null;
        }
    }
}

/// <summary>Grupos ocultos (JOB-013) y empresas bloqueadas (JOB-012), globales.</summary>
internal sealed class Exclusions(HashSet<Guid> hiddenGroups, HashSet<string> blockedCompanies)
{
    public static async Task<Exclusions> LoadAsync(JobFinderDbContext db, CancellationToken cancellationToken)
    {
        List<Guid> hidden = await db.HiddenGroups.AsNoTracking().Select(h => h.GroupId).ToListAsync(cancellationToken).ConfigureAwait(false);
        List<string> blocked = await db.BlockedCompanies.AsNoTracking().Select(b => b.CompanyKey).ToListAsync(cancellationToken).ConfigureAwait(false);
        return new Exclusions([.. hidden], new HashSet<string>(blocked, StringComparer.Ordinal));
    }

    public bool HidesGroup(Guid groupId) => hiddenGroups.Contains(groupId);

    public bool BlocksCompany(string company) => blockedCompanies.Count > 0 && blockedCompanies.Contains(JobGrouping.CompanyKey(company));
}
