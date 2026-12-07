using System.Net;
using System.Text;
using JobFinder.Sources.Abstractions;
using JobFinder.Sources.Infrastructure;
using Microsoft.Extensions.Logging;

namespace JobFinder.Sources.GetOnBoard;

/// <summary>
/// Get on Board (https://getonbrd.com/doc/openapi.yaml): bolsa tech con foco LATAM, API pública sin key.
/// Términos (T&amp;C §7.1): "Get on Board" como fuente junto a cada oferta con enlace a <c>public_url</c>,
/// aplicar en su página, refrescar cada 24 h y quitar lo que ya no devuelva (docs/sources.md).
/// </summary>
public sealed partial class GetOnBoardSource(SourceDependencies dependencies) : JsonApiSource<GetOnBoardResponse>(dependencies)
{
    private const string SearchUrl = "https://www.getonbrd.com/api/v0/search/jobs";

    // expand trae el nombre de la empresa y las claves de seniority y modalidad; lang=en, los países en inglés.
    private const string FixedParameters = "per_page=50&lang=en&expand=%5B%22company%22%2C%22seniority%22%2C%22modality%22%5D";

    /// <inheritdoc />
    public override SourceDescriptor Descriptor { get; } = new(
        "getonbrd",
        "Get on Board",
        SourceCapabilities.Keyword | SourceCapabilities.Salary | SourceCapabilities.Seniority,
        // Get on Board no publica cifra (T&C §7.1 g: "respetar los límites"). 30/hora es conservador.
        new RateLimitPolicy(30, TimeSpan.FromHours(1)),
        new Attribution("Ofertas de Get on Board", new Uri("https://www.getonbrd.com")),
        null,
        // T&C §7.1: refrescar cada 24 h y quitar en 24 h lo que la API ya no devuelve.
        new CachePolicy(TimeSpan.FromHours(1), TimeSpan.FromHours(24)));

    /// <inheritdoc />
    protected override HttpRequestMessage BuildRequest(SourceQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        string keywords = string.Join(' ', query.Keywords.Where(k => !string.IsNullOrWhiteSpace(k)).Select(k => k.Trim()));
        string url = keywords.Length == 0
            ? $"{SearchUrl}?{FixedParameters}"
            : $"{SearchUrl}?query={Uri.EscapeDataString(keywords)}&{FixedParameters}";
        return new HttpRequestMessage(HttpMethod.Get, new Uri(url));
    }

    /// <inheritdoc />
    protected override IEnumerable<JobPosting> Map(GetOnBoardResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        if (response.Data is null)
        {
            throw new SourceResponseException(Descriptor.Id, "la respuesta no trae la lista 'data'");
        }

        return response.Data.Select(job => job?.Attributes is null ? null! : MapJob(job, job.Attributes));
    }

    private JobPosting MapJob(GetOnBoardJob job, GetOnBoardJobAttributes a)
    {
        // Los términos exigen mandar a quien aplica a la página de la oferta en Get on Board.
        (Uri? apply, Uri? detail) = ApplyLinks.Choose(null, job.Links?.PublicUrl);
        string? modality = a.RemoteModality?.Trim().ToLowerInvariant();
        return new JobPosting(
            Descriptor.Id,
            job.Id!,
            a.Title!,
            a.Company?.Data?.Attributes?.Name!,
            apply!,
            detail,
            Description(a),
            ModeOf(modality),
            Countries(job.Id, modality, a.Countries),
            [], // fully_remote no declara alcance; remote_local trae regiones solo como ids sin nombre.
            Salary(a),
            SeniorityOf(a.Seniority?.Data?.Attributes?.LocaleKey),
            UnixTime.FromSeconds(a.PublishedAt),
            Extra(modality, a));
    }

    /// <summary>Proyecto, funciones, requisitos, deseables y beneficios, cada uno con su título.</summary>
    private static string Description(GetOnBoardJobAttributes a)
    {
        var html = new StringBuilder();
        Append(html, null, a.Projects);
        Append(html, a.FunctionsHeadline, a.Functions);
        Append(html, a.DescriptionHeadline, a.Description);
        Append(html, a.DesirableHeadline, a.Desirable);
        Append(html, a.BenefitsHeadline, a.Benefits);
        return html.ToString();

        static void Append(StringBuilder html, string? headline, string? section)
        {
            if (string.IsNullOrWhiteSpace(section))
            {
                return;
            }

            if (!string.IsNullOrWhiteSpace(headline))
            {
                // El título es texto plano: se escapa para que la base no lo tome como marcado.
                html.Append("<h3>").Append(WebUtility.HtmlEncode(headline.Trim())).Append("</h3>");
            }

            html.Append(section);
        }
    }

    private static WorkMode ModeOf(string? modality) => modality switch
    {
        "fully_remote" or "remote_local" => WorkMode.Remote,
        "hybrid" => WorkMode.Hybrid,
        "no_remote" => WorkMode.Onsite,
        _ => WorkMode.Unknown, // temporarily_remote: ni remoto permanente ni se sabe qué sigue
    };

    /// <summary>Solo las ofertas con oficina traen países reales; en las remotas el valor es "Remote".</summary>
    private List<string> Countries(string? externalId, string? modality, IReadOnlyList<string?>? names)
    {
        var countries = new List<string>();
        if (names is null || modality is not ("hybrid" or "no_remote" or "temporarily_remote"))
        {
            return countries;
        }

        foreach (string? name in names)
        {
            string? code = CountryNames.ToCode(name);
            if (code is null)
            {
                LogUnknownCountry(Logger, externalId, name);
            }
            else if (!countries.Contains(code, StringComparer.Ordinal))
            {
                countries.Add(code);
            }
        }

        return countries;
    }

    /// <summary>Get on Board publica todos los salarios en USD por mes (web y T&amp;C §1.1).</summary>
    private static SalaryRange? Salary(GetOnBoardJobAttributes a) =>
        a.MinSalary is null && a.MaxSalary is null ? null : new SalaryRange(a.MinSalary, a.MaxSalary, "USD", SalaryPeriod.Month);

    private static Seniority? SeniorityOf(string? localeKey) => localeKey?.Trim().ToLowerInvariant() switch
    {
        "junior" => Seniority.Junior,
        "semi_senior" => Seniority.Mid,
        "senior" => Seniority.Senior,
        "expert" => Seniority.Lead, // nivel más alto de contribuidor individual
        _ => null,
    };


    private static Dictionary<string, string> Extra(string? modality, GetOnBoardJobAttributes a)
    {
        var extra = new Dictionary<string, string>(StringComparer.Ordinal);
        if (!string.IsNullOrWhiteSpace(modality))
        {
            extra["remoteModality"] = modality;
        }

        if (a.Modality?.Data?.Attributes?.LocaleKey is { Length: > 0 } contract)
        {
            extra["modality"] = contract.Trim();
        }

        if (!string.IsNullOrWhiteSpace(a.CategoryName))
        {
            extra["category"] = a.CategoryName.Trim();
        }

        return extra;
    }

    [LoggerMessage(EventId = 2101, Level = LogLevel.Debug, Message = "País de Get on Board sin código ISO, se quita ({ExternalId}): {Name}")]
    private static partial void LogUnknownCountry(ILogger logger, string? externalId, string? name);
}
