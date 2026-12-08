using JobFinder.Sources.Abstractions;

namespace JobFinder.Sources.Infrastructure;

/// <summary>
/// Normaliza y valida una oferta antes de entregarla (ADR-007). La inválida se descarta con motivo
/// (SRC-008). Lo que no es creíble se quita, porque desconocido es vacío (SRC-001):
/// <list type="bullet">
/// <item>países o regiones fuera del vocabulario (SRC-004);</item>
/// <item>valores de enum que no existen (modalidad, seniority, periodo de salario);</item>
/// <item>salario negativo o con mínimo mayor que el máximo; moneda que no es un código de 3 letras;</item>
/// <item>fecha de publicación anterior a 2000 o más de un día en el futuro.</item>
/// </list>
/// </summary>
internal static partial class JobPostingValidator
{
    private static readonly DateTimeOffset EarliestPublishedAt = new(2000, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static readonly TimeSpan ClockSkew = TimeSpan.FromDays(1);

    public static (JobPosting? Posting, string? Rejection, IReadOnlyList<string> Dropped) Normalize(
        JobPosting posting, string sourceId, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(posting.ExternalId))
        {
            return Reject("sin identificador externo");
        }

        string title = HtmlText.ToInlineText(posting.Title);
        if (title.Length == 0)
        {
            return Reject("sin título");
        }

        string company = HtmlText.ToInlineText(posting.Company);
        if (company.Length == 0)
        {
            return Reject("sin empresa");
        }

        if (posting.ApplyUrl is not { IsAbsoluteUri: true } apply || apply.Scheme != Uri.UriSchemeHttps)
        {
            return Reject("sin URL para aplicar absoluta https");
        }

        var dropped = new List<string>();
        List<string> countries = Clean(posting.AllowedCountries, c => c.Trim().ToUpperInvariant(), CountryCodes.IsValid, "país", dropped);
        List<string> regions = Clean(posting.AllowedRegions, r => r.Trim().ToUpperInvariant(), Regions.IsKnown, "región", dropped);
        Uri? detail = posting.DetailUrl is { IsAbsoluteUri: true } d && (d.Scheme == Uri.UriSchemeHttps || d.Scheme == Uri.UriSchemeHttp) && d != apply
            ? d
            : null;

        JobPosting normalized = posting with
        {
            SourceId = sourceId,
            ExternalId = posting.ExternalId.Trim(),
            Title = title,
            Company = company,
            DetailUrl = detail,
            Mode = Enum.IsDefined(posting.Mode) ? posting.Mode : Drop(WorkMode.Unknown, $"modalidad '{(int)posting.Mode}'", dropped),
            Seniority = posting.Seniority is not { } level || Enum.IsDefined(level) ? posting.Seniority : Drop<Seniority?>(null, $"seniority '{(int)level}'", dropped),
            Salary = CleanSalary(posting.Salary, dropped),
            PublishedAt = CleanPublishedAt(posting.PublishedAt, now, dropped),
            ExpiresAt = CleanExpiresAt(posting.ExpiresAt, CleanPublishedAt(posting.PublishedAt, now, []), dropped),
            DescriptionText = HtmlText.ToPlainText(posting.DescriptionText),
            AllowedCountries = countries,
            AllowedRegions = regions,
            Extra = posting.Extra ?? new Dictionary<string, string>(),
        };
        return (normalized, null, dropped);

        (JobPosting?, string?, IReadOnlyList<string>) Reject(string reason) => (null, reason, []);
    }

    private static SalaryRange? CleanSalary(SalaryRange? salary, List<string> dropped)
    {
        if (salary is null)
        {
            return null;
        }

        if (salary.Min < 0 || salary.Max < 0 || salary.Min > salary.Max || (salary.Min is null && salary.Max is null))
        {
            dropped.Add($"salario '{salary.Min}–{salary.Max}'");
            return null;
        }

        string? currency = salary.Currency?.Trim().ToUpperInvariant();
        if (currency is not null && !CurrencyCode().IsMatch(currency))
        {
            dropped.Add($"moneda '{salary.Currency}'");
            currency = null;
        }

        SalaryPeriod period = Enum.IsDefined(salary.Period) ? salary.Period : Drop(SalaryPeriod.Unknown, $"periodo de salario '{(int)salary.Period}'", dropped);
        return salary with { Currency = currency, Period = period };
    }

    private static T Drop<T>(T replacement, string value, List<string> dropped)
    {
        dropped.Add(value);
        return replacement;
    }

    /// <summary>Un vencimiento anterior a la publicación es inverosímil y queda desconocido (SRC-015).</summary>
    private static DateTimeOffset? CleanExpiresAt(DateTimeOffset? expiresAt, DateTimeOffset? publishedAt, List<string> dropped)
    {
        if (expiresAt is { } value && publishedAt is { } published && value < published)
        {
            dropped.Add($"vencimiento '{value:O}' anterior a la publicación");
            return null;
        }

        return expiresAt;
    }

    private static DateTimeOffset? CleanPublishedAt(DateTimeOffset? publishedAt, DateTimeOffset now, List<string> dropped)
    {
        if (publishedAt is { } value && (value < EarliestPublishedAt || value > now + ClockSkew))
        {
            dropped.Add($"fecha de publicación '{value:O}'");
            return null;
        }

        return publishedAt;
    }

    [System.Text.RegularExpressions.GeneratedRegex("^[A-Z]{3}$")]
    private static partial System.Text.RegularExpressions.Regex CurrencyCode();

    private static List<string> Clean(
        IReadOnlyList<string>? values,
        Func<string, string> normalize,
        Func<string, bool> isValid,
        string label,
        List<string> dropped)
    {
        var result = new List<string>();
        foreach (string value in values ?? [])
        {
            string candidate = normalize(value ?? string.Empty);
            if (!isValid(candidate))
            {
                dropped.Add($"{label} '{value}'");
            }
            else if (!result.Contains(candidate))
            {
                result.Add(candidate);
            }
        }

        return result;
    }
}
