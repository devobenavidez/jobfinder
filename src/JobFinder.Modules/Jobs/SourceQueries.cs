using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using JobFinder.Modules.Profiles.Definition;
using JobFinder.Sources.Abstractions;

namespace JobFinder.Modules.Jobs;

/// <summary>Consulta a las fuentes desde un perfil y su clave de caché (JOB-010, ADR-009).</summary>
public static class SourceQueries
{
    /// <summary>
    /// La ventana de publicación se lleva al inicio del día (UTC): así la consulta, y su caché, no
    /// cambian de una búsqueda a otra del mismo día.
    /// </summary>
    public static SourceQuery From(ProfileDefinition profile, DateTimeOffset now) => new(
        Canonical(profile.Keywords),
        Canonical(profile.TitleTerms),
        profile.ResidenceCountry,
        profile.PublishedWithinDays is int days ? new DateTimeOffset(now.UtcDateTime.Date, TimeSpan.Zero).AddDays(-days) : null,
        Settings: null);

    /// <summary>Orden ordinal fijo: reordenar los términos del perfil no cambia la consulta ni su caché.</summary>
    private static string[] Canonical(IEnumerable<string> terms) => [.. terms.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];

    /// <summary>sha256 del <see cref="SourceQuery"/> en forma canónica (campos en orden fijo).</summary>
    public static string Hash(SourceQuery query)
    {
        string canonical = JsonSerializer.Serialize(new
        {
            keywords = query.Keywords,
            titleTerms = query.TitleTerms,
            country = query.CountryCode,
            publishedSince = query.PublishedSince?.UtcDateTime.ToString("O", System.Globalization.CultureInfo.InvariantCulture),
            settings = query.Settings?.GetRawText(),
        });
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));
    }
}
