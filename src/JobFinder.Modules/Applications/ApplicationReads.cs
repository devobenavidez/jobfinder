using System.Text.Json;
using JobFinder.Modules.Jobs;
using JobFinder.Modules.Profiles.Definition;
using JobFinder.Persistence;
using JobFinder.Persistence.Applications;
using JobFinder.Persistence.Jobs;
using JobFinder.Sources.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace JobFinder.Modules.Applications;

/// <summary>Lecturas de postulaciones: "Sin respuesta" se calcula al leer (APP-003) y el contenido según APP-007.</summary>
internal static class ApplicationReads
{
    private static JsonSerializerOptions Json => ProfileJson.Options;

    /// <summary>Contenido de una oferta tal como la dio su fuente.</summary>
    public static ApplicationContent Content(JobPosting p) => new(
        p.Title, p.Company, p.DescriptionText, p.Mode.ToString(), p.AllowedCountries, p.AllowedRegions,
        p.Salary, p.Seniority?.ToString(), p.DetailUrl, p.PublishedAt);

    public static string Serialize(ApplicationContent content) => JsonSerializer.Serialize(content, Json);

    /// <summary>N de cada perfil, de su versión vigente (APP-003); sin perfil, 21.</summary>
    public static async Task<Dictionary<Guid, int>> StaleAfterDaysAsync(JobFinderDbContext db, IEnumerable<Guid?> profileIds, CancellationToken cancellationToken)
    {
        Guid[] ids = [.. profileIds.OfType<Guid>().Distinct()];
        var definitions = await db.SearchProfiles.AsNoTracking()
            .Where(p => ids.Contains(p.Id))
            .Join(db.SearchProfileVersions.AsNoTracking(), p => new { ProfileId = p.Id, Number = p.CurrentVersion }, v => new { v.ProfileId, v.Number },
                (p, v) => new { p.Id, v.Definition })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return definitions.ToDictionary(d => d.Id, d => ProfileDefinitions.FromJson(d.Definition).StaleAfterDays);
    }

    public static int StaleAfterDays(Dictionary<Guid, int> byProfile, Guid? profileId) =>
        profileId is { } id && byProfile.TryGetValue(id, out int days) ? days : ApplicationStates.DefaultStaleAfterDays;

    public static ApplicationSummary Summary(Application a, DateTimeOffset now, int staleAfterDays) => new(
        a.Id, a.Origin, a.Title, a.Company, a.SourceName, a.Status, a.AppliedAt, a.LastActivityAt,
        ApplicationStates.DaysSince(a.LastActivityAt, now),
        ApplicationStates.IsStale(a.Status, a.LastActivityAt, now, staleAfterDays),
        a.ArchivedAt is not null,
        a.ProfileId);

    public static async Task<ApplicationDetail?> DetailAsync(
        JobFinderDbContext db, IEnumerable<IJobSource> sources, TimeProvider clock, Guid id, CancellationToken cancellationToken)
    {
        Application? application = await db.Applications.AsNoTracking()
            .Include(a => a.Events)
            .SingleOrDefaultAsync(a => a.Id == id, cancellationToken)
            .ConfigureAwait(false);
        if (application is null)
        {
            return null;
        }

        DateTimeOffset now = clock.GetUtcNow();
        int staleAfterDays = StaleAfterDays(await StaleAfterDaysAsync(db, [application.ProfileId], cancellationToken).ConfigureAwait(false), application.ProfileId);
        string? profileName = application.ProfileId is { } profileId
            ? await db.SearchProfiles.AsNoTracking().Where(p => p.Id == profileId).Select(p => p.Name).SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false)
            : null;
        (ApplicationContent? content, string? notice) = await ContentAsync(db, [.. sources.Select(s => s.Descriptor)], now, application, cancellationToken).ConfigureAwait(false);

        return new ApplicationDetail(
            Summary(application, now, staleAfterDays),
            application.GroupId,
            application.SourceId,
            application.ApplyUrl is null ? null : new Uri(application.ApplyUrl),
            application.ProfileVersion,
            profileName,
            application.CvLabel,
            application.ArchivedAt,
            staleAfterDays,
            content,
            notice,
            ApplicationStates.Next(application.Status),
            ApplicationStates.IsFinal(application.Status),
            [.. application.Events
                .OrderBy(e => e.At).ThenBy(e => e.Id)
                .Select(e => new ApplicationEventItem(e.Id, e.At, e.Kind, e.FromStatus, e.ToStatus, e.Note))]);
    }

    /// <summary>
    /// APP-007: el snapshot si lo hay; si la fuente fija antigüedad máxima, la oferta viva mientras esté
    /// vigente (mismo criterio que JOB-011) y después el aviso de contenido retirado.
    /// </summary>
    private static async Task<(ApplicationContent? Content, string? Notice)> ContentAsync(
        JobFinderDbContext db, IReadOnlyCollection<SourceDescriptor> descriptors, DateTimeOffset now, Application application, CancellationToken cancellationToken)
    {
        if (application.Snapshot is not null)
        {
            return (JsonSerializer.Deserialize<ApplicationContent>(application.Snapshot, Json), null);
        }

        if (application.Origin != ApplicationOrigin.Search || application.GroupId is not { } groupId || application.SourceId is not { } sourceId)
        {
            return (null, null);
        }

        TimeSpan? maxAge = SourceTerms.MaxAgeOf(descriptors, sourceId);
        StoredPosting? live = await db.JobPostings.AsNoTracking()
            .Where(p => p.GroupId == groupId && p.SourceId == sourceId)
            .OrderByDescending(p => p.LastConfirmedAt)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        if (live is not null && (maxAge is null || now - live.LastConfirmedAt < maxAge))
        {
            return (Content(JsonSerializer.Deserialize<JobPosting>(live.Data, Json)!), null);
        }

        return (null, $"Oferta de {application.SourceName ?? sourceId}: contenido retirado según sus términos.");
    }
}
