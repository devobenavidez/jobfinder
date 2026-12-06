using System.Globalization;
using JobFinder.Sources.Abstractions;
using JobFinder.Sources.Infrastructure;
using Microsoft.Extensions.Logging;

namespace JobFinder.Sources.Himalayas;

/// <summary>
/// Himalayas (https://himalayas.app/docs/remote-jobs-api): bolsa de empleos remotos con búsqueda por
/// palabra clave y país. Sin key. Términos: atribución visible a Himalayas, <c>applicationLink</c> sin
/// cambios para aplicar y no reenviar las ofertas a otros portales (docs/sources.md).
/// </summary>
public sealed partial class HimalayasSource(SourceDependencies dependencies) : JsonApiSource<HimalayasResponse>(dependencies)
{
    private const string SearchUrl = "https://himalayas.app/jobs/api/search";

    /// <inheritdoc />
    public override SourceDescriptor Descriptor { get; } = new(
        "himalayas",
        "Himalayas",
        SourceCapabilities.Keyword | SourceCapabilities.LocationFilter | SourceCapabilities.Salary | SourceCapabilities.Seniority,
        // Sin key, Himalayas no publica cifra (con key: 60/min, 10.000/día). 30/hora es conservador.
        new RateLimitPolicy(30, TimeSpan.FromHours(1)),
        new Attribution("Ofertas de Himalayas", new Uri("https://himalayas.app")),
        null);

    /// <inheritdoc />
    protected override HttpRequestMessage BuildRequest(SourceQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        var parameters = new List<string>(2);
        string keywords = string.Join(' ', query.Keywords.Where(k => !string.IsNullOrWhiteSpace(k)).Select(k => k.Trim()));
        if (keywords.Length > 0)
        {
            parameters.Add("q=" + Uri.EscapeDataString(keywords));
        }

        // Un solo país por petición; Himalayas incluye las ofertas abiertas a todo el mundo.
        if (!string.IsNullOrWhiteSpace(query.CountryCode))
        {
            parameters.Add("country=" + Uri.EscapeDataString(query.CountryCode.Trim()));
        }

        string url = parameters.Count == 0 ? SearchUrl : $"{SearchUrl}?{string.Join('&', parameters)}";
        return new HttpRequestMessage(HttpMethod.Get, new Uri(url));
    }

    /// <inheritdoc />
    protected override IEnumerable<JobPosting> Map(HimalayasResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        if (response.Jobs is null)
        {
            throw new SourceResponseException(Descriptor.Id, "la respuesta no trae la lista 'jobs'");
        }

        return response.Jobs.Select(job => job is null ? null! : MapJob(job));
    }

    private JobPosting MapJob(HimalayasJob job)
    {
        // Himalayas no expone el formulario directo y sus términos exigen su propio enlace para aplicar.
        (Uri? apply, Uri? detail) = ApplyLinks.Choose(null, job.ApplicationLink);
        (IReadOnlyList<string> countries, IReadOnlyList<string> regions) = Location(job);
        return new JobPosting(
            Descriptor.Id,
            job.Id!,
            job.Title!,
            job.CompanyName!,
            apply!,
            detail,
            job.Description ?? string.Empty,
            WorkMode.Remote, // Himalayas solo publica empleos remotos ("the full remote jobs feed").
            countries,
            regions,
            Salary(job),
            SeniorityOf(job.Seniority),
            FromUnix(job.PubDate),
            Extra(job));
    }

    /// <summary>Vacío = abierta a todo el mundo (documentado); con países, cada nombre a ISO o fuera.</summary>
    private (IReadOnlyList<string> Countries, IReadOnlyList<string> Regions) Location(HimalayasJob job)
    {
        if (job.LocationRestrictions is null)
        {
            return ([], []);
        }

        if (job.LocationRestrictions.Count == 0)
        {
            return ([], [Regions.Worldwide]);
        }

        var countries = new List<string>(job.LocationRestrictions.Count);
        foreach (string? name in job.LocationRestrictions)
        {
            string? code = HimalayasCountries.ToCode(name);
            if (code is null)
            {
                LogUnknownCountry(Logger, job.Id, name);
            }
            else if (!countries.Contains(code, StringComparer.Ordinal))
            {
                countries.Add(code);
            }
        }

        return (countries, []);
    }

    /// <summary>Solo con algún monto; la moneda sola no es un salario.</summary>
    private static SalaryRange? Salary(HimalayasJob job)
    {
        if (job.MinSalary is null && job.MaxSalary is null)
        {
            return null;
        }

        SalaryPeriod period = job.SalaryPeriod?.Trim().ToUpperInvariant() switch
        {
            "HOURLY" => SalaryPeriod.Hour,
            "MONTHLY" => SalaryPeriod.Month,
            "ANNUAL" => SalaryPeriod.Year,
            _ => SalaryPeriod.Unknown, // weekly y fortnightly no tienen equivalente en el contrato
        };
        return new SalaryRange(job.MinSalary, job.MaxSalary, job.Currency, period);
    }

    /// <summary>
    /// <c>Entry-level</c>, <c>Mid-level</c> y <c>Senior</c> tienen equivalente; <c>Manager</c>,
    /// <c>Director</c> y <c>Executive</c> no (son gestión, no <see cref="Seniority.Lead"/>). Si los
    /// valores no llevan todos al mismo nivel, queda desconocido (SRC-001).
    /// </summary>
    private static Seniority? SeniorityOf(IReadOnlyList<string?>? values)
    {
        if (values is null || values.Count == 0)
        {
            return null;
        }

        Seniority?[] levels = [.. values.Select(v => v?.Trim().ToUpperInvariant() switch
        {
            "ENTRY-LEVEL" => Seniority.Junior,
            "MID-LEVEL" => Seniority.Mid,
            "SENIOR" => Seniority.Senior,
            _ => (Seniority?)null,
        }).Distinct()];
        return levels.Length == 1 ? levels[0] : null;
    }

    private static DateTimeOffset? FromUnix(long? seconds)
    {
        const long min = -62_135_596_800; // DateTimeOffset.MinValue
        const long max = 253_402_300_799; // DateTimeOffset.MaxValue
        return seconds is >= min and <= max ? DateTimeOffset.FromUnixTimeSeconds(seconds.Value) : null;
    }

    private static Dictionary<string, string> Extra(HimalayasJob job)
    {
        var extra = new Dictionary<string, string>(StringComparer.Ordinal);
        if (!string.IsNullOrWhiteSpace(job.EmploymentType))
        {
            extra["employmentType"] = job.EmploymentType.Trim();
        }

        if (FromUnix(job.ExpiryDate) is { } expires)
        {
            extra["expiresAt"] = expires.ToString("O", CultureInfo.InvariantCulture);
        }

        if (!string.IsNullOrWhiteSpace(job.CompanySlug))
        {
            extra["companySlug"] = job.CompanySlug.Trim();
        }

        if (job.TimezoneRestrictions is { Count: > 0 } zones)
        {
            extra["timezoneRestrictions"] = string.Join(',', zones.Select(z => z.ToString(CultureInfo.InvariantCulture)));
        }

        return extra;
    }

    [LoggerMessage(EventId = 2001, Level = LogLevel.Debug, Message = "País de Himalayas sin código ISO, se quita ({ExternalId}): {Name}")]
    private static partial void LogUnknownCountry(ILogger logger, string? externalId, string? name);
}
