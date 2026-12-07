namespace JobFinder.Modules.Sources;

/// <summary>Fuente disponible, para elegir en el wizard (JF-004).</summary>
/// <param name="Id">Id estable (<c>docs/sources.md</c>).</param>
/// <param name="DisplayName">Nombre para mostrar.</param>
/// <param name="Capabilities">Filtros que la fuente aplica del lado del servidor (Keyword, LocationFilter…).</param>
/// <param name="AttributionText">Atribución que exigen sus términos, si la hay.</param>
/// <param name="AttributionUrl">Enlace de la atribución.</param>
public sealed record SourceInfo(string Id, string DisplayName, IReadOnlyList<string> Capabilities, string? AttributionText, Uri? AttributionUrl);
