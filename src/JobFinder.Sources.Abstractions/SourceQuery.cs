using System.Text.Json;

namespace JobFinder.Sources.Abstractions;

/// <summary>Consulta a una fuente, derivada de un perfil de búsqueda.</summary>
/// <param name="Keywords">Palabras clave.</param>
/// <param name="TitleTerms">Términos que deben aparecer en el título.</param>
/// <param name="CountryCode">País de residencia, ISO 3166-1 alfa-2 (por ejemplo "CO").</param>
/// <param name="PublishedSince">Solo ofertas publicadas desde esta fecha, si la fuente lo soporta.</param>
/// <param name="Settings">Configuración de la fuente para este perfil (ver <see cref="SourceDescriptor.SettingsType"/>).</param>
public sealed record SourceQuery(
    IReadOnlyList<string> Keywords,
    IReadOnlyList<string> TitleTerms,
    string? CountryCode,
    DateTimeOffset? PublishedSince,
    JsonElement? Settings)
{
    /// <summary>Consulta sin filtros.</summary>
    public static SourceQuery Empty { get; } = new([], [], null, null, null);
}
