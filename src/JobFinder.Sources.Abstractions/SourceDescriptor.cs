namespace JobFinder.Sources.Abstractions;

/// <summary>Identidad y términos de uso de una fuente (SRC-009).</summary>
/// <param name="Id">Identificador estable en kebab-case, el mismo de <c>docs/sources.md</c>.</param>
/// <param name="DisplayName">Nombre para mostrar.</param>
/// <param name="Capabilities">Qué filtros soporta la API de la fuente.</param>
/// <param name="RateLimit">Límite de llamadas declarado por los términos de la fuente.</param>
/// <param name="Attribution">Atribución exigida por los términos, o <c>null</c> si no la exigen.</param>
/// <param name="SettingsType">Tipo de la configuración por perfil, o <c>null</c> si no tiene.</param>
public sealed record SourceDescriptor(
    string Id,
    string DisplayName,
    SourceCapabilities Capabilities,
    RateLimitPolicy RateLimit,
    Attribution? Attribution,
    Type? SettingsType);

/// <summary>Filtros que la API de la fuente sabe aplicar del lado del servidor.</summary>
[Flags]
public enum SourceCapabilities
{
    /// <summary>Ninguno.</summary>
    None = 0,
    /// <summary>Búsqueda por palabra clave.</summary>
    Keyword = 1,
    /// <summary>Filtro por ubicación.</summary>
    LocationFilter = 2,
    /// <summary>Recorre una lista de empresas (ATS).</summary>
    CompanyList = 4,
    /// <summary>Informa salario.</summary>
    Salary = 8,
    /// <summary>Informa seniority.</summary>
    Seniority = 16,
}

/// <summary>Límite de llamadas: como máximo <paramref name="Permits"/> por ventana fija de <paramref name="Window"/>.</summary>
/// <param name="Permits">Llamadas permitidas por ventana (mayor que cero).</param>
/// <param name="Window">Duración de la ventana (mayor que cero).</param>
public sealed record RateLimitPolicy(int Permits, TimeSpan Window);

/// <summary>Atribución que exigen los términos de una fuente.</summary>
/// <param name="Text">Texto a mostrar, por ejemplo "Ofertas de Remote OK".</param>
/// <param name="Url">Enlace de vuelta a la fuente.</param>
public sealed record Attribution(string Text, Uri Url);
