using System.Text.Json;
using JobFinder.Modules.Jobs.Matching;
using JobFinder.Modules.Profiles.Definition;
using JobFinder.Persistence;
using JobFinder.Persistence.Jobs;
using JobFinder.Sources.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace JobFinder.Modules.Jobs;

/// <summary>
/// Ejecuta una búsqueda (JOB-001): por fuente decide caché fresco, llamada o respaldo (JOB-010,
/// JOB-011), guarda y agrupa las ofertas (JOB-007, JOB-008), las evalúa (JOB-002…006) y registra las
/// nuevas para el perfil (JOB-009). Solo conoce <see cref="IJobSource"/> y su descriptor (ADR-002).
/// </summary>
internal sealed partial class SearchRunner(
    JobFinderDbContext db, IEnumerable<IJobSource> sources, PostingRetirement retirement, SearchRunGate gate, TimeProvider clock, ILogger<SearchRunner> logger)
{
    private static JsonSerializerOptions Json => ProfileJson.Options;

    /// <summary>Corre la búsqueda con la versión vigente; el perfil debe existir y estar activo. Una a la vez (<see cref="SearchRunGate"/>).</summary>
    public async Task<Guid> RunAsync(Guid profileId, int version, ProfileDefinition profile, CancellationToken cancellationToken)
    {
        using IDisposable turn = await gate.EnterAsync(cancellationToken).ConfigureAwait(false);
        DateTimeOffset started = clock.GetUtcNow();
        await retirement.RunAsync(cancellationToken).ConfigureAwait(false);

        SourceQuery query = SourceQueries.From(profile, started);
        string hash = SourceQueries.Hash(query);
        List<IJobSource> selected = [.. sources.Where(s => profile.Sources.Count == 0 || profile.Sources.Contains(s.Descriptor.Id))];

        List<Fetch> fetches = [];
        foreach (IJobSource source in selected)
        {
            SourceResponse? saved = await db.SourceResponses
                .SingleOrDefaultAsync(r => r.SourceId == source.Descriptor.Id && r.QueryHash == hash, cancellationToken)
                .ConfigureAwait(false);
            fetches.Add(new Fetch(source, saved));
        }

        Outcome[] outcomes = await Task.WhenAll(fetches.Select(f => FetchAsync(f, query, started, cancellationToken))).ConfigureAwait(false);

        // ADR-011: de una fuente con listado completo, lo que estaba en la respuesta anterior de esta
        // consulta y falta en una nueva y válida ya no está publicado. Se calcula antes de reemplazarla.
        HashSet<string> freshComplete = new(StringComparer.Ordinal);
        List<(string SourceId, List<string> Missing)> absent = [];
        foreach ((Fetch fetch, Outcome outcome) in fetches.Zip(outcomes))
        {
            if (outcome.Status.State == SourceRunState.Queried && fetch.Source.Descriptor.ListingIsComplete)
            {
                freshComplete.Add(fetch.Source.Descriptor.Id);
                if (fetch.Saved is { } previous)
                {
                    HashSet<string> current = [.. outcome.Postings.Select(p => p.ExternalId)];
                    absent.Add((fetch.Source.Descriptor.Id, [.. Read(previous).Select(p => p.ExternalId).Where(id => !current.Contains(id))]));
                }
            }
        }

        foreach (Outcome outcome in outcomes.Where(o => o.Status.State == SourceRunState.Queried))
        {
            SaveResponse(outcome, hash, started);
        }

        foreach ((string sourceId, List<string> missing) in absent.Where(a => a.Missing.Count > 0))
        {
            await db.JobPostings
                .Where(p => p.SourceId == sourceId && missing.Contains(p.ExternalId) && p.ClosedAt == null)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.ClosedAt, started).SetProperty(p => p.ClosedBy, ClosureReason.Absent), cancellationToken)
                .ConfigureAwait(false);
        }

        List<(StoredPosting Stored, JobPosting Posting)> postings = await UpsertPostingsAsync(outcomes, freshComplete, started, cancellationToken).ConfigureAwait(false);
        Exclusions exclusions = await Exclusions.LoadAsync(db, cancellationToken).ConfigureAwait(false);
        List<SearchRunResult> results = Evaluate(postings, profile, started, selected.ToDictionary(s => s.Descriptor.Id, s => s.Descriptor, StringComparer.Ordinal), exclusions);
        await MarkNewAsync(profileId, results, started, cancellationToken).ConfigureAwait(false);

        var run = new SearchRun
        {
            Id = Guid.CreateVersion7(started),
            ProfileId = profileId,
            ProfileVersion = version,
            StartedAt = started,
            FinishedAt = clock.GetUtcNow(),
            Sources = JsonSerializer.Serialize(outcomes.Select(o => o.Status).ToList(), Json),
        };
        run.Results.AddRange(results);
        db.SearchRuns.Add(run);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return run.Id;
    }

    /// <summary>Caché fresco, o llamada con respaldo en lo guardado si la fuente está limitada o falla (JOB-010).</summary>
    private async Task<Outcome> FetchAsync(Fetch fetch, SourceQuery query, DateTimeOffset now, CancellationToken cancellationToken)
    {
        SourceDescriptor d = fetch.Source.Descriptor;
        SourceResponse? usable = fetch.Saved is { } saved && (d.Cache.MaxAge is not { } max || now - saved.FetchedAt < max) ? saved : null;
        if (usable is not null && now - usable.FetchedAt < d.Cache.FreshFor)
        {
            List<JobPosting> cached = Read(usable);
            return new Outcome(new SourceRunStatus(d.Id, d.DisplayName, SourceRunState.Cached, cached.Count, usable.FetchedAt, null), cached, usable.FetchedAt);
        }

        try
        {
            var fresh = new List<JobPosting>();
            await foreach (JobPosting posting in fetch.Source.SearchAsync(query, cancellationToken).ConfigureAwait(false))
            {
                fresh.Add(posting);
            }

            return new Outcome(new SourceRunStatus(d.Id, d.DisplayName, SourceRunState.Queried, fresh.Count, null, null), fresh, now);
        }
        catch (SourceRateLimitedException ex)
        {
            return Fallback(d, SourceRunState.Limited, usable, now + ex.RetryAfter);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            LogSourceFailed(logger, d.Id, ex);
            return Fallback(d, SourceRunState.Failed, usable, null);
        }
    }

    private static Outcome Fallback(SourceDescriptor d, SourceRunState state, SourceResponse? usable, DateTimeOffset? limitedUntil)
    {
        List<JobPosting> saved = usable is null ? [] : Read(usable);
        return new Outcome(new SourceRunStatus(d.Id, d.DisplayName, state, saved.Count, usable?.FetchedAt, limitedUntil), saved, usable?.FetchedAt);
    }

    private void SaveResponse(Outcome outcome, string hash, DateTimeOffset now)
    {
        string json = JsonSerializer.Serialize(outcome.Postings, Json);
        SourceResponse? existing = db.SourceResponses.Local.SingleOrDefault(r => r.SourceId == outcome.Status.SourceId && r.QueryHash == hash);
        if (existing is null)
        {
            db.SourceResponses.Add(new SourceResponse { SourceId = outcome.Status.SourceId, QueryHash = hash, FetchedAt = now, Postings = json });
        }
        else
        {
            existing.FetchedAt = now;
            existing.Postings = json;
        }
    }

    /// <summary>Guarda cada oferta por (fuente, id externo) y la asigna a un grupo (JOB-007); un grupo existente no cambia.</summary>
    private async Task<List<(StoredPosting, JobPosting)>> UpsertPostingsAsync(
        Outcome[] outcomes, HashSet<string> freshComplete, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var incoming = outcomes
            .Where(o => o.ConfirmedAt is not null)
            .SelectMany(o => o.Postings.Select(p => (Posting: p, ConfirmedAt: o.ConfirmedAt!.Value)))
            .DistinctBy(x => (x.Posting.SourceId, x.Posting.ExternalId))
            .ToList();
        if (incoming.Count == 0)
        {
            return [];
        }

        string[] sourceIds = [.. incoming.Select(x => x.Posting.SourceId).Distinct()];
        string[] externalIds = [.. incoming.Select(x => x.Posting.ExternalId).Distinct()];
        Dictionary<(string, string), StoredPosting> existing = (await db.JobPostings
                .Where(p => sourceIds.Contains(p.SourceId) && externalIds.Contains(p.ExternalId))
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false))
            .ToDictionary(p => (p.SourceId, p.ExternalId));
        // La identidad sobrevive al retiro (JOB-009): lo retirado que vuelve cae en su grupo.
        string[] identityKeys = [.. incoming.Select(x => PostingIdentity.KeyOf(x.Posting.SourceId, x.Posting.ExternalId)).Distinct()];
        Dictionary<string, PostingIdentity> identities = await db.PostingIdentities
            .Where(p => identityKeys.Contains(p.Key))
            .ToDictionaryAsync(p => p.Key, cancellationToken)
            .ConfigureAwait(false);

        var keyed = incoming.Select(x => (x.Posting, x.ConfirmedAt,
            Url: JobGrouping.NormalizeUrl(x.Posting.ApplyUrl), Key: JobGrouping.CompanyTitleKey(x.Posting.Company, x.Posting.Title))).ToList();
        string[] urls = [.. keyed.Select(k => k.Url).Distinct()];
        string[] keys = [.. keyed.Select(k => k.Key).Distinct()];
        List<StoredPosting> candidates = await db.JobPostings.AsNoTracking()
            .Where(p => urls.Contains(p.NormalizedApplyUrl) || keys.Contains(p.CompanyTitleKey))
            .OrderBy(p => p.GroupId) // si varios coinciden, gana siempre el mismo
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var result = new List<(StoredPosting, JobPosting)>(keyed.Count);
        foreach (var (posting, confirmedAt, url, key) in keyed)
        {
            string data = JsonSerializer.Serialize(posting, Json);
            if (existing.TryGetValue((posting.SourceId, posting.ExternalId), out StoredPosting? stored))
            {
                stored.Data = data;
                stored.PublishedAt = posting.PublishedAt;
                stored.NormalizedApplyUrl = url;
                stored.CompanyTitleKey = key;
                if (confirmedAt > stored.LastConfirmedAt)
                {
                    stored.LastConfirmedAt = confirmedAt;
                }

                // ADR-011: se reabre por el mismo camino por el que se cerró.
                if (stored.ClosedBy == ClosureReason.Absent && freshComplete.Contains(posting.SourceId))
                {
                    stored.ClosedAt = null;
                    stored.ClosedBy = null;
                }
            }
            else
            {
                // Dentro de una misma fuente manda el id externo: solo se agrupa con otras fuentes.
                string identityKey = PostingIdentity.KeyOf(posting.SourceId, posting.ExternalId);
                Guid groupId = identities.TryGetValue(identityKey, out PostingIdentity? identity)
                    ? identity.GroupId
                    : candidates.FirstOrDefault(c => c.SourceId != posting.SourceId
                        && JobGrouping.SameOffer(c.NormalizedApplyUrl, c.CompanyTitleKey, c.PublishedAt, url, key, posting.PublishedAt))?.GroupId
                      ?? Guid.CreateVersion7(confirmedAt);
                if (identity is null)
                {
                    db.PostingIdentities.Add(new PostingIdentity { Key = identityKey, GroupId = groupId });
                }

                stored = new StoredPosting
                {
                    Id = Guid.CreateVersion7(confirmedAt),
                    SourceId = posting.SourceId,
                    ExternalId = posting.ExternalId,
                    GroupId = groupId,
                    NormalizedApplyUrl = url,
                    CompanyTitleKey = key,
                    PublishedAt = posting.PublishedAt,
                    Data = data,
                    FirstSeenAt = clock.GetUtcNow(),
                    LastConfirmedAt = confirmedAt,
                };
                db.JobPostings.Add(stored);
                candidates.Add(stored);
            }

            stored.ExpiresAt = posting.ExpiresAt;
            Closure.ApplyExpiry(stored, now);
            result.Add((stored, posting));
        }

        return result;
    }

    /// <summary>
    /// Elegibilidad, filtros y puntaje por oferta; por grupo, las que pasan, la de mejor puntaje
    /// primero (JOB-002…JOB-008). Guarda la foto de cada enlace de fuentes sin <c>MaxAge</c>: la
    /// ejecución se ve como quedó (JOB-001); lo de Get on Board no se guarda aparte (JOB-011).
    /// </summary>
    private static List<SearchRunResult> Evaluate(
        List<(StoredPosting Stored, JobPosting Posting)> postings, ProfileDefinition profile, DateTimeOffset now,
        Dictionary<string, SourceDescriptor> descriptors, Exclusions exclusions)
    {
        var passing = new List<(StoredPosting Stored, JobPosting Posting, Score Score, bool Confirmed)>();
        foreach ((StoredPosting stored, JobPosting posting) in postings)
        {
            // JOB-012, JOB-013, JOB-016: lo bloqueado, lo oculto y lo cerrado no entra en búsquedas nuevas.
            if (Closure.IsClosed(stored, now) || exclusions.HidesGroup(stored.GroupId) || exclusions.BlocksCompany(posting.Company))
            {
                continue;
            }

            EligibilityStatus eligibility = Eligibility.Evaluate(posting, profile.ResidenceCountry, profile.AcceptedRegions);
            if (eligibility == EligibilityStatus.NotEligible || PostingFilter.Check(posting, profile, now) is not null)
            {
                continue;
            }

            passing.Add((stored, posting, Scoring.Calculate(posting, profile, eligibility, now), eligibility == EligibilityStatus.Confirmed));
        }

        return [.. passing
            .GroupBy(p => p.Stored.GroupId)
            .Select(group =>
            {
                var ordered = group
                    .OrderByDescending(p => p.Score.Total)
                    .ThenBy(p => p.Stored.SourceId, StringComparer.Ordinal)
                    .ThenBy(p => p.Stored.ExternalId, StringComparer.Ordinal)
                    .ToList();
                return new SearchRunResult
                {
                    GroupId = group.Key,
                    PostingIds = [.. ordered.Select(p => p.Stored.Id)],
                    Snapshot = RunReads.SerializeSnapshot(ordered
                        .Where(p => descriptors.TryGetValue(p.Stored.SourceId, out SourceDescriptor? d) && d.Cache.MaxAge is null)
                        .ToDictionary(p => p.Stored.Id, p => RunReads.Link(p.Posting, descriptors[p.Stored.SourceId].DisplayName))),
                    Score = ordered[0].Score.Total,
                    Factors = JsonSerializer.Serialize(ordered[0].Score.Factors, Json),
                    EligibilityConfirmed = ordered.Any(p => p.Confirmed),
                };
            })];
    }

    /// <summary>Nuevo = grupo que este perfil no vio en ninguna ejecución anterior (JOB-009).</summary>
    private async Task MarkNewAsync(Guid profileId, List<SearchRunResult> results, DateTimeOffset now, CancellationToken cancellationToken)
    {
        Guid[] groups = [.. results.Select(r => r.GroupId)];
        HashSet<Guid> seen = [.. await db.ProfileSeenGroups
            .Where(s => s.ProfileId == profileId && groups.Contains(s.GroupId))
            .Select(s => s.GroupId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false)];
        foreach (SearchRunResult result in results)
        {
            result.IsNew = !seen.Contains(result.GroupId);
            if (result.IsNew)
            {
                db.ProfileSeenGroups.Add(new ProfileSeenGroup { ProfileId = profileId, GroupId = result.GroupId, FirstSeenAt = now });
            }
        }
    }

    private static List<JobPosting> Read(SourceResponse response) =>
        JsonSerializer.Deserialize<List<JobPosting>>(response.Postings, Json) ?? [];

    [LoggerMessage(Level = LogLevel.Warning, Message = "La fuente {SourceId} falló en la búsqueda; se usa su última respuesta guardada si la hay.")]
    private static partial void LogSourceFailed(ILogger logger, string sourceId, Exception exception);

    private sealed record Fetch(IJobSource Source, SourceResponse? Saved);

    /// <param name="Status">Estado de la fuente para la ejecución.</param>
    /// <param name="Postings">Ofertas que aportó (frescas o guardadas).</param>
    /// <param name="ConfirmedAt">Cuándo se obtuvieron las ofertas (ahora o la fecha de la respuesta guardada); null si no hay.</param>
    private sealed record Outcome(SourceRunStatus Status, IReadOnlyList<JobPosting> Postings, DateTimeOffset? ConfirmedAt);
}
