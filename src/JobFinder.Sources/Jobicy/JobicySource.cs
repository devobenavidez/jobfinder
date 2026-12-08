using System.Globalization;
using JobFinder.Sources.Abstractions;
using JobFinder.Sources.Infrastructure;
using Microsoft.Extensions.Logging;

namespace JobFinder.Sources.Jobicy;

/// <summary>
/// Jobicy (https://jobicy.com/jobs-rss-feed): bolsa de empleos remotos, ofertas de los últimos 7 días con
/// 3 h de retraso. Sin key. Términos: citar a Jobicy con enlace, aplicar por el <c>url</c> que da la API
/// y no iniciar más de una pasada automatizada por hora (docs/sources.md).
/// </summary>
public sealed partial class JobicySource(SourceDependencies dependencies) : JsonApiSource<JobicyResponse>(dependencies), IJobStatusSource
{
    private const string SearchUrl = "https://jobicy.com/api/jobs?count=100";
    private const string StatusUrl = "https://jobicy.com/api/jobs/status";
    private const int MaxTagLength = 140;

    /// <inheritdoc />
    public override SourceDescriptor Descriptor { get; } = new(
        "jobicy",
        "Jobicy",
        SourceCapabilities.Keyword | SourceCapabilities.Salary | SourceCapabilities.Seniority,
        // "Start a new automated pass no more than once per hour."
        new RateLimitPolicy(1, TimeSpan.FromHours(1)),
        new Attribution("Ofertas de Jobicy", new Uri("https://jobicy.com")),
        null,
        // Una pasada por hora como máximo: reusar menos de eso no ahorra llamadas.
        new CachePolicy(TimeSpan.FromHours(1), null),
        // /api/jobs/status (SRC-016): gratis, 1-100 ids por petición; "start routine status synchronization
        // hourly or less frequently; sequential batches in a pass are allowed". La pasada horaria la
        // programa Jobs; el límite propio deja hasta 10 lotes (1.000 ofertas) por hora.
        new StatusCheckPolicy(100, new RateLimitPolicy(10, TimeSpan.FromHours(1)), AvoidMinuteZero: true));

    /// <inheritdoc />
    public Task<IReadOnlyDictionary<string, PostingStatus>> GetStatusesAsync(
        IReadOnlyCollection<string> externalIds, CancellationToken cancellationToken) =>
        CheckStatusesAsync<JobicyStatusResponse>(externalIds, BuildStatusRequest, MapStatuses, cancellationToken);

    private static HttpRequestMessage BuildStatusRequest(IReadOnlyList<string> ids) =>
        new(HttpMethod.Get, new Uri($"{StatusUrl}?ids={string.Join(',', ids.Select(Uri.EscapeDataString))}"));

    /// <summary>"unknown" o un valor nuevo nunca cierran una oferta (ADR-011).</summary>
    private static IEnumerable<KeyValuePair<string, PostingStatus>> MapStatuses(JobicyStatusResponse response) =>
        (response.Jobs ?? [])
            .Where(job => job?.Id is not null)
            .Select(job => KeyValuePair.Create(
                job!.Id!.Value.ToString(CultureInfo.InvariantCulture),
                job.Status?.Trim().ToLowerInvariant() switch
                {
                    "active" => PostingStatus.Open,
                    "closed" => PostingStatus.Closed,
                    _ => PostingStatus.Unknown,
                }));

    /// <inheritdoc />
    protected override HttpRequestMessage BuildRequest(SourceQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        string tag = Tag(query.Keywords);
        string url = tag.Length == 0 ? SearchUrl : $"{SearchUrl}&tag={Uri.EscapeDataString(tag)}";
        return new HttpRequestMessage(HttpMethod.Get, new Uri(url));
    }

    /// <summary>
    /// Palabras clave en O (coma). Cada alternativa necesita 2 caracteres o más, sin comas ni comillas
    /// (que Jobicy interpreta), y el total no pasa de 140; las que no caben se dejan fuera.
    /// </summary>
    internal static string Tag(IEnumerable<string> keywords)
    {
        var tag = new List<string>();
        int length = 0;
        foreach (string keyword in keywords)
        {
            string clean = string.Join(' ', (keyword ?? string.Empty)
                .Replace(',', ' ').Replace('"', ' ')
                .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
            int added = clean.Length + (tag.Count > 0 ? 1 : 0);
            if (clean.Length < 2 || length + added > MaxTagLength || tag.Contains(clean, StringComparer.OrdinalIgnoreCase))
            {
                continue;
            }

            tag.Add(clean);
            length += added;
        }

        return string.Join(',', tag);
    }

    /// <inheritdoc />
    protected override IEnumerable<JobPosting> Map(JobicyResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        if (response.Jobs is null)
        {
            throw new SourceResponseException(Descriptor.Id, "la respuesta no trae la lista 'jobs'");
        }

        return response.Jobs.Select(job => job is null ? null! : MapJob(job));
    }

    private JobPosting MapJob(JobicyJob job)
    {
        // Sin key, url es la página de Jobicy, y los términos piden aplicar por ese enlace.
        (Uri? apply, Uri? detail) = ApplyLinks.Choose(null, job.Url);
        string? externalId = job.Id?.ToString(CultureInfo.InvariantCulture);
        (IReadOnlyList<string> countries, IReadOnlyList<string> regions) = Location(externalId, job.JobGeo);
        return new JobPosting(
            Descriptor.Id,
            externalId!,
            job.JobTitle!,
            job.CompanyName!,
            apply!,
            detail,
            job.JobDescription ?? string.Empty,
            WorkMode.Remote, // Jobicy solo publica empleos remotos; jobGeo es la elegibilidad remota.
            countries,
            regions,
            Salary(job),
            SeniorityOf(job.JobLevelSlugs),
            job.PubDate,
            Extra(job),
            job.ExpiryDate); // SRC-015: vencimiento que da la API
    }

    /// <summary>Cada parte de <c>jobGeo</c> es región conocida, país o se quita con log (SRC-001).</summary>
    private (IReadOnlyList<string> Countries, IReadOnlyList<string> Regions) Location(string? externalId, string? geo)
    {
        var countries = new List<string>();
        var regions = new List<string>();
        foreach (string part in (geo ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (RegionNames.ToRegion(part) is { } region)
            {
                AddOnce(regions, region);
            }
            else if (CountryNames.ToCode(part) is { } code)
            {
                AddOnce(countries, code);
            }
            else
            {
                LogUnknownLocation(Logger, externalId, part);
            }
        }

        return (countries, regions);

        static void AddOnce(List<string> list, string value)
        {
            if (!list.Contains(value, StringComparer.Ordinal))
            {
                list.Add(value);
            }
        }
    }

    /// <summary>Solo con algún monto; moneda y periodo como vienen.</summary>
    private static SalaryRange? Salary(JobicyJob job)
    {
        if (job.SalaryMin is null && job.SalaryMax is null)
        {
            return null;
        }

        SalaryPeriod period = job.SalaryPeriod?.Trim().ToUpperInvariant() switch
        {
            "HOURLY" => SalaryPeriod.Hour,
            "MONTHLY" => SalaryPeriod.Month,
            "YEARLY" => SalaryPeriod.Year,
            _ => SalaryPeriod.Unknown,
        };
        return new SalaryRange(job.SalaryMin, job.SalaryMax, job.SalaryCurrency, period);
    }

    /// <summary>
    /// <c>director</c> es gestión, no <see cref="Seniority.Lead"/> (misma decisión que Himalayas). Si los
    /// niveles no llevan todos al mismo valor, queda desconocido (SRC-001).
    /// </summary>
    private static Seniority? SeniorityOf(IReadOnlyList<string?>? slugs)
    {
        if (slugs is null || slugs.Count == 0)
        {
            return null;
        }

        Seniority?[] levels = [.. slugs.Select(s => s?.Trim().ToLowerInvariant() switch
        {
            "entry-level" or "junior" => Seniority.Junior,
            "midweight" => Seniority.Mid,
            "senior" => Seniority.Senior,
            _ => (Seniority?)null,
        }).Distinct()];
        return levels.Length == 1 ? levels[0] : null;
    }

    private static Dictionary<string, string> Extra(JobicyJob job)
    {
        var extra = new Dictionary<string, string>(StringComparer.Ordinal);
        AddList(extra, "jobType", job.JobType);
        AddList(extra, "industry", job.JobIndustry);
        if (!string.IsNullOrWhiteSpace(job.CompanySlug))
        {
            extra["companySlug"] = job.CompanySlug.Trim();
        }

        return extra;

        static void AddList(Dictionary<string, string> extra, string key, IReadOnlyList<string?>? values)
        {
            string joined = string.Join(", ", (values ?? []).Where(v => !string.IsNullOrWhiteSpace(v)).Select(v => v!.Trim()));
            if (joined.Length > 0)
            {
                extra[key] = joined;
            }
        }
    }

    [LoggerMessage(EventId = 2201, Level = LogLevel.Debug, Message = "Ubicación de Jobicy sin equivalente, se quita ({ExternalId}): {Location}")]
    private static partial void LogUnknownLocation(ILogger logger, string? externalId, string location);
}
