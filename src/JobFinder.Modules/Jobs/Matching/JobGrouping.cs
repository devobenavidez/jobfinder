using System.Text.RegularExpressions;
using JobFinder.Sources.Abstractions;

namespace JobFinder.Modules.Jobs.Matching;

/// <summary>
/// Cuándo dos ofertas de fuentes distintas son la misma (JOB-007): misma URL para aplicar
/// normalizada, o misma empresa y título normalizados con publicaciones a no más de 14 días (si ambas
/// la dicen). No se comparan descripciones: mejor dos tarjetas que perder una.
/// </summary>
public static partial class JobGrouping
{
    private static readonly TimeSpan MaxPublishedGap = TimeSpan.FromDays(14);

    private static readonly string[] CompanySuffixes =
        ["inc", "llc", "ltd", "limited", "corp", "corporation", "co", "gmbh", "sa", "sas", "sl", "srl", "bv", "ag", "plc", "spa", "sa de cv"];

    public static bool SameOffer(JobPosting a, JobPosting b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        return SameOffer(
            NormalizeUrl(a.ApplyUrl), CompanyTitleKey(a.Company, a.Title), a.PublishedAt,
            NormalizeUrl(b.ApplyUrl), CompanyTitleKey(b.Company, b.Title), b.PublishedAt);
    }

    /// <summary>La misma comparación con las claves ya calculadas (las que se guardan con cada oferta).</summary>
    public static bool SameOffer(
        string urlA, string keyA, DateTimeOffset? publishedA, string urlB, string keyB, DateTimeOffset? publishedB) =>
        string.Equals(urlA, urlB, StringComparison.Ordinal)
        || (string.Equals(keyA, keyB, StringComparison.Ordinal)
            && (publishedA is null || publishedB is null || (publishedA.Value - publishedB.Value).Duration() <= MaxPublishedGap));

    /// <summary>URL sin parámetros de tracking (<c>utm_*</c>, <c>ref</c>, <c>source</c>…), sin barra final, dominio en minúsculas.</summary>
    public static string NormalizeUrl(Uri url)
    {
        ArgumentNullException.ThrowIfNull(url);
        IEnumerable<string> query = url.Query.TrimStart('?')
            .Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Where(pair => !IsTracking(pair.Split('=')[0]));
        string queryText = string.Join('&', query);
        string path = url.AbsolutePath.TrimEnd('/');
        return $"{url.Scheme}://{url.Host.ToLowerInvariant()}{(url.IsDefaultPort ? string.Empty : ":" + url.Port)}{path}"
            + (queryText.Length > 0 ? "?" + queryText : string.Empty);
    }

    /// <summary>Empresa y título sin mayúsculas, tildes, puntuación ni sufijos societarios.</summary>
    public static string CompanyTitleKey(string company, string title) => $"{Company(company)}|{Words(title)}";

    /// <summary>Empresa normalizada como en JOB-007: la clave de la lista de bloqueadas (JOB-012).</summary>
    public static string CompanyKey(string company) => Company(company);

    private static string Company(string company)
    {
        string words = Words(company);
        foreach (string suffix in CompanySuffixes.OrderByDescending(s => s.Length))
        {
            if (words.EndsWith(" " + suffix, StringComparison.Ordinal))
            {
                return words[..^(suffix.Length + 1)];
            }
        }

        return words;
    }

    /// <summary>Normalizado, con la puntuación quitada (S.A.S. → sas) y espacios simples.</summary>
    private static string Words(string value)
    {
        string normalized = TextMatch.Normalize(value);
        string joined = Acronym().Replace(normalized, m => m.Value.Replace(".", string.Empty, StringComparison.Ordinal));
        return Spaces().Replace(NotWord().Replace(joined, " "), " ").Trim();
    }

    private static bool IsTracking(string name) =>
        name.StartsWith("utm_", StringComparison.OrdinalIgnoreCase)
        || name is "ref" or "source" or "src" or "via" or "gh_src" or "lever-source" or "fbclid" or "gclid";

    [GeneratedRegex(@"\b(?:\p{L}\.){2,}", RegexOptions.None, 1000)]
    private static partial Regex Acronym();

    [GeneratedRegex(@"[^\p{L}\p{N}#+]+", RegexOptions.None, 1000)]
    private static partial Regex NotWord();

    [GeneratedRegex(@"\s+", RegexOptions.None, 1000)]
    private static partial Regex Spaces();
}
