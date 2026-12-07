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
    public static PostingLink Link(JobPosting p, string sourceName) => new(
        p.SourceId, sourceName, p.ExternalId, p.Title, p.Company, p.ApplyUrl, p.DetailUrl,
        p.Mode, p.AllowedCountries, p.AllowedRegions, p.Salary, p.Seniority?.ToString(), p.PublishedAt);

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

        List<RunResultItem> items = [.. run.Results
            .Select(result => new RunResultItem(
                result.GroupId,
                result.Score,
                JsonSerializer.Deserialize<List<ScoreFactor>>(result.Factors, Json) ?? [],
                result.EligibilityConfirmed,
                result.IsNew,
                firstSeen.GetValueOrDefault(result.GroupId, run.StartedAt),
                visibility.Links(result)))
            .Where(item => item.Postings.Count > 0)
            .OrderByDescending(item => item.Score)
            .ThenByDescending(item => item.FirstSeenAt)
            .ThenBy(item => item.GroupId)];

        return new RunDetail(Summary(run, items.Count, items.Count(i => i.IsNew)), items);
    }

    /// <summary>Qué enlaces de cada resultado se pueden mostrar hoy.</summary>
    private sealed class Visibility
    {
        private readonly Dictionary<Guid, StoredPosting> _live;
        private readonly Dictionary<string, SourceDescriptor> _sources;
        private readonly DateTimeOffset _now;

        private Visibility(Dictionary<Guid, StoredPosting> live, Dictionary<string, SourceDescriptor> sources, DateTimeOffset now)
        {
            _live = live;
            _sources = sources;
            _now = now;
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
                    links.Add(Link(JsonSerializer.Deserialize<JobPosting>(stored.Data, Json)!, Name(stored.SourceId)));
                }
            }

            return links;
        }

        /// <summary>Si el resultado tiene algún enlace que se puede mostrar (sin leer el contenido).</summary>
        public bool Shows(SearchRunResult result)
        {
            Dictionary<Guid, PostingLink> snapshot = Snapshot(result);
            return result.PostingIds.Any(id => snapshot.ContainsKey(id) || (_live.TryGetValue(id, out StoredPosting? stored) && IsCurrent(stored)));
        }

        /// <summary>JOB-011: lo de una fuente con <c>MaxAge</c> no se muestra pasado ese plazo sin confirmar, aunque el retiro no haya corrido.</summary>
        private bool IsCurrent(StoredPosting stored) =>
            !_sources.TryGetValue(stored.SourceId, out SourceDescriptor? d) || d.Cache.MaxAge is not { } max || _now - stored.LastConfirmedAt < max;

        private string Name(string sourceId) => _sources.TryGetValue(sourceId, out SourceDescriptor? d) ? d.DisplayName : sourceId;

        private static Dictionary<Guid, PostingLink> Snapshot(SearchRunResult result) =>
            JsonSerializer.Deserialize<Dictionary<Guid, PostingLink>>(result.Snapshot, Json) ?? [];
    }
}
