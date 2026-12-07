using System.Text.Json;
using JobFinder.Modules.Jobs.Matching;
using JobFinder.Modules.Profiles.Definition;
using JobFinder.Persistence;
using JobFinder.Persistence.Jobs;
using JobFinder.Sources.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace JobFinder.Modules.Jobs;

/// <summary>Lecturas de ejecuciones: resumen y resultados tal como quedaron (salvo lo retirado por JOB-011).</summary>
internal static class RunReads
{
    private static JsonSerializerOptions Json => ProfileJson.Options;

    public static RunSummary Summary(SearchRun run, int total, int fresh) => new(
        run.Id, run.ProfileId, run.ProfileVersion, run.StartedAt, run.FinishedAt, total, fresh,
        JsonSerializer.Deserialize<List<SourceRunStatus>>(run.Sources, Json) ?? []);

    public static async Task<List<RunSummary>> ListAsync(JobFinderDbContext db, Guid profileId, CancellationToken cancellationToken)
    {
        var runs = await db.SearchRuns.AsNoTracking()
            .Where(r => r.ProfileId == profileId)
            .OrderByDescending(r => r.StartedAt)
            .Select(r => new { Run = r, Total = r.Results.Count, New = r.Results.Count(x => x.IsNew) })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return [.. runs.Select(r => Summary(r.Run, r.Total, r.New))];
    }

    public static async Task<RunDetail?> DetailAsync(JobFinderDbContext db, IEnumerable<IJobSource> sources, Guid runId, CancellationToken cancellationToken)
    {
        SearchRun? run = await db.SearchRuns.AsNoTracking()
            .Include(r => r.Results)
            .SingleOrDefaultAsync(r => r.Id == runId, cancellationToken)
            .ConfigureAwait(false);
        if (run is null)
        {
            return null;
        }

        Guid[] postingIds = [.. run.Results.SelectMany(r => r.PostingIds).Distinct()];
        Guid[] groupIds = [.. run.Results.Select(r => r.GroupId)];
        Dictionary<Guid, StoredPosting> postings = await db.JobPostings.AsNoTracking()
            .Where(p => postingIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, cancellationToken)
            .ConfigureAwait(false);
        Dictionary<Guid, DateTimeOffset> firstSeen = await db.ProfileSeenGroups.AsNoTracking()
            .Where(s => s.ProfileId == run.ProfileId && groupIds.Contains(s.GroupId))
            .ToDictionaryAsync(s => s.GroupId, s => s.FirstSeenAt, cancellationToken)
            .ConfigureAwait(false);
        Dictionary<string, string> names = sources.ToDictionary(s => s.Descriptor.Id, s => s.Descriptor.DisplayName, StringComparer.Ordinal);

        List<RunResultItem> items = [.. run.Results
            .Select(result => new RunResultItem(
                result.GroupId,
                result.Score,
                JsonSerializer.Deserialize<List<ScoreFactor>>(result.Factors, Json) ?? [],
                result.EligibilityConfirmed,
                result.IsNew,
                firstSeen.GetValueOrDefault(result.GroupId, run.StartedAt),
                [.. result.PostingIds.Where(postings.ContainsKey).Select(id => Link(postings[id], names))]))
            .Where(item => item.Postings.Count > 0)
            .OrderByDescending(item => item.Score)
            .ThenByDescending(item => item.FirstSeenAt)];

        return new RunDetail(Summary(run, run.Results.Count, run.Results.Count(r => r.IsNew)), items);
    }

    private static PostingLink Link(StoredPosting stored, Dictionary<string, string> names)
    {
        JobPosting p = JsonSerializer.Deserialize<JobPosting>(stored.Data, Json)!;
        return new PostingLink(
            p.SourceId, names.GetValueOrDefault(p.SourceId, p.SourceId), p.ExternalId, p.Title, p.Company, p.ApplyUrl, p.DetailUrl,
            p.Mode, p.AllowedCountries, p.AllowedRegions, p.Salary, p.Seniority?.ToString(), p.PublishedAt);
    }
}
