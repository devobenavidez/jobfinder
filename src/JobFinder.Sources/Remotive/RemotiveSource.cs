using System.Globalization;
using JobFinder.Sources.Abstractions;
using JobFinder.Sources.Infrastructure;
using Microsoft.Extensions.Logging;

namespace JobFinder.Sources.Remotive;

/// <summary>
/// Remotive (https://github.com/remotive-com/remote-jobs-api): bolsa de empleos remotos, ofertas con 24 h
/// de retraso. Sin key. Términos: enlazar a la URL de Remotive y mencionarla, no reenviar a otros portales,
/// máximo 4 llamadas al día (docs/sources.md).
/// </summary>
/// <remarks>
/// <c>search</c> busca la cadena completa como subcadena, así que no sirve para varias palabras clave; con
/// solo 4 llamadas al día se pide toda la categoría de software y el filtrado lo hace el módulo Jobs.
/// </remarks>
public sealed partial class RemotiveSource(SourceDependencies dependencies) : JsonApiSource<RemotiveResponse>(dependencies)
{
    private const string SearchUrl = "https://remotive.com/api/remote-jobs?category=software-dev";

    /// <inheritdoc />
    public override SourceDescriptor Descriptor { get; } = new(
        "remotive",
        "Remotive",
        SourceCapabilities.None,
        // "we advise max. 4 times a day"; más de 2 por minuto se bloquea.
        new RateLimitPolicy(4, TimeSpan.FromDays(1)),
        new Attribution("Ofertas de Remotive", new Uri("https://remotive.com")),
        null,
        // 4 llamadas al día: una cada 6 h.
        new CachePolicy(TimeSpan.FromHours(6), null),
        // ADR-011: se pide la categoría entera; Map rechaza una respuesta parcial.
        ListingIsComplete: true);

    /// <inheritdoc />
    protected override HttpRequestMessage BuildRequest(SourceQuery query) =>
        new(HttpMethod.Get, new Uri(SearchUrl));

    /// <inheritdoc />
    protected override IEnumerable<JobPosting> Map(RemotiveResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        if (response.Jobs is null)
        {
            throw new SourceResponseException(Descriptor.Id, "la respuesta no trae la lista 'jobs'");
        }

        // ListingIsComplete (ADR-011): solo con la categoría completa lo que falta ya no está publicado.
        if (response.JobCount is not { } count || response.TotalJobCount is not { } total || count != total)
        {
            throw new SourceResponseException(Descriptor.Id, "respuesta parcial: job-count distinto de total-job-count");
        }

        return response.Jobs.Select(job => job is null ? null! : MapJob(job));
    }

    private JobPosting MapJob(RemotiveJob job)
    {
        // Los términos exigen enlazar a la página de la oferta en Remotive.
        (Uri? apply, Uri? detail) = ApplyLinks.Choose(null, job.Url);
        string? externalId = job.Id?.ToString(CultureInfo.InvariantCulture);
        (IReadOnlyList<string> countries, IReadOnlyList<string> regions) = Location(externalId, job.CandidateRequiredLocation);
        return new JobPosting(
            Descriptor.Id,
            externalId!,
            job.Title!,
            job.CompanyName!,
            apply!,
            detail,
            job.Description ?? string.Empty,
            WorkMode.Remote, // Remotive solo publica empleos remotos.
            countries,
            regions,
            null, // el salario es texto libre: no se interpreta (SRC-001); va en Extra["salary"].
            null, // Remotive no informa seniority.
            PublishedAt(job.PublicationDate),
            Extra(job));
    }

    /// <summary>Regiones y países; las zonas horarias no son elegibilidad y se descartan.</summary>
    private (IReadOnlyList<string> Countries, IReadOnlyList<string> Regions) Location(string? externalId, string? location)
    {
        var countries = new List<string>();
        var regions = new List<string>();
        foreach (string part in (location ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (RegionNames.ToRegion(part) is { } region)
            {
                AddOnce(regions, region);
            }
            else if (CountryNames.ToCode(part) is { } code)
            {
                AddOnce(countries, code);
            }
            else if (!part.EndsWith("timezones", StringComparison.OrdinalIgnoreCase)
                && !part.EndsWith("timezone", StringComparison.OrdinalIgnoreCase))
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

    /// <summary>Remotive no da zona horaria; se toma como UTC (decisión confirmada, ver docs/sources.md).</summary>
    private static DateTimeOffset? PublishedAt(string? value) =>
        DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out DateTimeOffset date)
            ? date
            : null;

    private static Dictionary<string, string> Extra(RemotiveJob job)
    {
        var extra = new Dictionary<string, string>(StringComparer.Ordinal);
        Add(extra, "jobType", job.JobType);
        Add(extra, "category", job.Category);
        Add(extra, "salary", job.Salary);
        Add(extra, "location", job.CandidateRequiredLocation);
        Add(extra, "tags", string.Join(", ", (job.Tags ?? []).Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => t!.Trim())));
        return extra;

        static void Add(Dictionary<string, string> extra, string key, string? value)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                extra[key] = value.Trim();
            }
        }
    }

    [LoggerMessage(EventId = 2301, Level = LogLevel.Debug, Message = "Ubicación de Remotive sin equivalente, se quita ({ExternalId}): {Location}")]
    private static partial void LogUnknownLocation(ILogger logger, string? externalId, string location);
}
