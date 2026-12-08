using System.Text.Json;
using JobFinder.Modules.Jobs.Matching;
using JobFinder.Modules.Profiles.Definition;
using JobFinder.Persistence;
using JobFinder.Persistence.Jobs;
using JobFinder.Sources.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace JobFinder.Modules.Jobs;

/// <summary>
/// Lecturas de ejecuciones: resultados tal como quedaron (la foto de cada enlace, JOB-001), salvo lo
/// de fuentes con <c>MaxAge</c>, que se lee vivo y nunca con más de ese plazo (JOB-011).
/// </summary>
internal static class RunReads
{
    private static JsonSerializerOptions Json => ProfileJson.Options;

    public static RunSummary Summary(SearchRun run, int total, int fresh) => new(
        run.Id, run.ProfileId, run.ProfileVersion, run.StartedAt, run.FinishedAt, total, fresh,
        JsonSerializer.Deserialize<List<SourceRunStatus>>(run.Sources, Json) ?? []);

    /// <summary>Enlace de una oferta con el nombre de su fuente (JOB-008).</summary>
    public static PostingLink Link(JobPosting p, string sourceName, bool contentExpires = false) => new(
        p.SourceId, sourceName, p.ExternalId, p.Title, p.Company, p.ApplyUrl, p.DetailUrl,
        p.Mode, p.AllowedCountries, p.AllowedRegions, p.Salary, p.Seniority?.ToString(), p.PublishedAt, contentExpires);

    public static string SerializeSnapshot(Dictionary<Guid, PostingLink> links) => JsonSerializer.Serialize(links, Json);

    /// <summary>Totales iguales a lo que muestra el detalle: cuenta solo los resultados con algún enlace visible.</summary>
    public static async Task<List<RunSummary>> ListAsync(
        JobFinderDbContext db, IEnumerable<IJobSource> sources, TimeProvider clock, Guid profileId, CancellationToken cancellationToken)
    {
        List<SearchRun> runs = await db.SearchRuns.AsNoTracking()
            .Include(r => r.Results)
            .Where(r => r.ProfileId == profileId)
            .OrderByDescending(r => r.StartedAt)
            .ThenByDescending(r => r.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        Visibility visibility = await Visibility.LoadAsync(db, sources, clock, runs.SelectMany(r => r.Results), withData: false, cancellationToken).ConfigureAwait(false);
        return [.. runs.Select(run =>
        {
            List<SearchRunResult> shown = [.. run.Results.Where(visibility.Shows)];
            return Summary(run, shown.Count, shown.Count(r => r.IsNew));
        })];
    }

    public static async Task<RunDetail?> DetailAsync(
        JobFinderDbContext db, IEnumerable<IJobSource> sources, TimeProvider clock, Guid runId, CancellationToken cancellationToken)
    {
        SearchRun? run = await db.SearchRuns.AsNoTracking()
            .Include(r => r.Results)
            .SingleOrDefaultAsync(r => r.Id == runId, cancellationToken)
            .ConfigureAwait(false);
        if (run is null)
        {
            return null;
        }

        Visibility visibility = await Visibility.LoadAsync(db, sources, clock, run.Results, withData: true, cancellationToken).ConfigureAwait(false);
        Guid[] groupIds = [.. run.Results.Select(r => r.GroupId)];
        Dictionary<Guid, DateTimeOffset> firstSeen = await db.ProfileSeenGroups.AsNoTracking()
            .Where(s => s.ProfileId == run.ProfileId && groupIds.Contains(s.GroupId))
            .ToDictionaryAsync(s => s.GroupId, s => s.FirstSeenAt, cancellationToken)
            .ConfigureAwait(false);
        // APP-008: la postulación del grupo, en esta ejecución y en las siguientes.
        Dictionary<Guid, RunApplication> applications = await db.Applications.AsNoTracking()
            .Where(a => a.GroupId != null && groupIds.Contains(a.GroupId.Value))
            .ToDictionaryAsync(a => a.GroupId!.Value, a => new RunApplication(a.Id, a.Status), cancellationToken)
            .ConfigureAwait(false);
        // JOB-014: cómo está hoy cada oferta (oculta, empresa bloqueada, cerrada).
        Exclusions exclusions = await Exclusions.LoadAsync(db, cancellationToken).ConfigureAwait(false);
        Guid[] postingIds = [.. run.Results.SelectMany(r => r.PostingIds).Distinct()];
        DateTimeOffset now = clock.GetUtcNow();
        HashSet<Guid> existing = [];
        HashSet<Guid> closed = [];
        foreach (var p in await db.JobPostings.AsNoTracking()
            .Where(p => postingIds.Contains(p.Id))
            .Select(p => new { p.Id, p.ClosedAt, p.ExpiresAt })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false))
        {
            existing.Add(p.Id);
            if (Closure.IsClosed(new StoredPosting { ClosedAt = p.ClosedAt, ExpiresAt = p.ExpiresAt }, now))
            {
                closed.Add(p.Id);
            }
        }

        List<RunResultItem> items = [.. run.Results
            .Select(result => new RunResultItem(
                result.GroupId,
                result.Score,
                // La explicación sale de la mejor oferta (la primera): si ya no se puede mostrar, tampoco
                // su explicación, aunque el retiro todavía no la haya vaciado (JOB-011).
                visibility.ShowsBest(result) ? JsonSerializer.Deserialize<List<ScoreFactor>>(result.Factors, Json) ?? [] : [],
                result.EligibilityConfirmed,
                result.IsNew,
                firstSeen.GetValueOrDefault(result.GroupId, run.StartedAt),
                visibility.Links(result),
                applications.GetValueOrDefault(result.GroupId)))
            .Where(item => item.Postings.Count > 0)
            .Select(item =>
            {
                List<Guid> known = [.. run.Results.Single(r => r.GroupId == item.GroupId).PostingIds.Where(existing.Contains)];
                return item with
                {
                    Hidden = exclusions.HidesGroup(item.GroupId),
                    CompanyBlocked = item.Postings.Any(link => exclusions.BlocksCompany(link.Company)),
                    // Cerrada si todas sus ofertas que siguen guardadas lo están (lo retirado no cuenta).
                    Closed = known.Count > 0 && known.All(closed.Contains),
                };
            })];
        items = ResultOrder.Sort(items);

        return new RunDetail(Summary(run, items.Count, items.Count(i => i.IsNew)), items);
    }

    /// <summary>Qué enlaces de cada resultado se pueden mostrar hoy.</summary>
    private sealed class Visibility
    {
        private readonly Dictionary<Guid, StoredPosting> _live;
        private readonly Dictionary<string, SourceDescriptor> _sources;
        private readonly DateTimeOffset _now;
        private readonly TimeSpan _unknownMaxAge;

        private Visibility(Dictionary<Guid, StoredPosting> live, Dictionary<string, SourceDescriptor> sources, DateTimeOffset now)
        {
            _live = live;
            _sources = sources;
            _now = now;
            _unknownMaxAge = SourceTerms.UnknownSourceMaxAge(sources.Values);
        }

        public static async Task<Visibility> LoadAsync(
            JobFinderDbContext db, IEnumerable<IJobSource> sources, TimeProvider clock, IEnumerable<SearchRunResult> results,
            bool withData, CancellationToken cancellationToken)
        {
            // Solo hace falta leer vivo lo que no quedó en la foto.
            Guid[] ids = [.. results.SelectMany(r => r.PostingIds.Except(Snapshot(r).Keys)).Distinct()];
            IQueryable<StoredPosting> query = db.JobPostings.AsNoTracking().Where(p => ids.Contains(p.Id));
            if (!withData)
            {
                query = query.Select(p => new StoredPosting { Id = p.Id, SourceId = p.SourceId, LastConfirmedAt = p.LastConfirmedAt });
            }

            Dictionary<Guid, StoredPosting> live = await query.ToDictionaryAsync(p => p.Id, cancellationToken).ConfigureAwait(false);
            return new Visibility(live, sources.ToDictionary(s => s.Descriptor.Id, s => s.Descriptor, StringComparer.Ordinal), clock.GetUtcNow());
        }

        public List<PostingLink> Links(SearchRunResult result)
        {
            Dictionary<Guid, PostingLink> snapshot = Snapshot(result);
            var links = new List<PostingLink>(result.PostingIds.Count);
            foreach (Guid id in result.PostingIds)
            {
                if (snapshot.TryGetValue(id, out PostingLink? taken))
                {
                    links.Add(taken);
                }
                else if (_live.TryGetValue(id, out StoredPosting? stored) && IsCurrent(stored))
                {
                    links.Add(Link(JsonSerializer.Deserialize<JobPosting>(stored.Data, Json)!, Name(stored.SourceId), MaxAge(stored.SourceId) is not null));
                }
            }

            return links;
        }

        /// <summary>Si la mejor oferta del resultado, de la que sale su explicación, se puede mostrar.</summary>
        public bool ShowsBest(SearchRunResult result) =>
            result.PostingIds.Count > 0 && (Snapshot(result).ContainsKey(result.PostingIds[0])
                || (_live.TryGetValue(result.PostingIds[0], out StoredPosting? stored) && IsCurrent(stored)));

        /// <summary>Si el resultado tiene algún enlace que se puede mostrar (sin leer el contenido).</summary>
        public bool Shows(SearchRunResult result)
        {
            Dictionary<Guid, PostingLink> snapshot = Snapshot(result);
            return result.PostingIds.Any(id => snapshot.ContainsKey(id) || (_live.TryGetValue(id, out StoredPosting? stored) && IsCurrent(stored)));
        }

        /// <summary>
        /// JOB-011: lo de una fuente con <c>MaxAge</c> no se muestra pasado ese plazo sin confirmar, aunque
        /// el retiro no haya corrido. Una fuente que ya no está registrada usa el plazo más estricto.
        /// </summary>
        private bool IsCurrent(StoredPosting stored)
        {
            TimeSpan? max = MaxAge(stored.SourceId);
            return max is null || _now - stored.LastConfirmedAt < max;
        }

        private TimeSpan? MaxAge(string sourceId) => _sources.TryGetValue(sourceId, out SourceDescriptor? d) ? d.Cache.MaxAge : _unknownMaxAge;

        private string Name(string sourceId) => _sources.TryGetValue(sourceId, out SourceDescriptor? d) ? d.DisplayName : sourceId;

        private static Dictionary<Guid, PostingLink> Snapshot(SearchRunResult result) =>
            JsonSerializer.Deserialize<Dictionary<Guid, PostingLink>>(result.Snapshot, Json) ?? [];
    }
}
