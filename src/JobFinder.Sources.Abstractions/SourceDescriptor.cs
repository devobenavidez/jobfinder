namespace JobFinder.Sources.Abstractions;

/// <summary>Identidad y términos de uso de una fuente (SRC-009).</summary>
/// <param name="Id">Identificador estable en kebab-case, el mismo de <c>docs/sources.md</c>.</param>
/// <param name="DisplayName">Nombre para mostrar.</param>
/// <param name="Capabilities">Qué filtros soporta la API de la fuente.</param>
/// <param name="RateLimit">Límite de llamadas declarado por los términos de la fuente.</param>
/// <param name="Attribution">Atribución exigida por los términos, o <c>null</c> si no la exigen.</param>
/// <param name="SettingsType">Tipo de la configuración por perfil, o <c>null</c> si no tiene.</param>
/// <param name="Cache">Cuánto se reusa una respuesta y su antigüedad máxima según los términos (ADR-009, SRC-014).</param>
/// <param name="StatusCheck">
/// Términos de la consulta de estado, si la fuente implementa <see cref="IJobStatusSource"/> (SRC-016, ADR-011).
/// </param>
/// <param name="ListingIsComplete">
/// Cada respuesta válida trae el listado entero de su consulta: lo que falta ya no está publicado (ADR-011).
/// El adaptador lo garantiza rechazando una respuesta parcial.
/// </param>
public sealed record SourceDescriptor(
    string Id,
    string DisplayName,
    SourceCapabilities Capabilities,
    RateLimitPolicy RateLimit,
    Attribution? Attribution,
    Type? SettingsType,
    CachePolicy Cache,
    StatusCheckPolicy? StatusCheck = null,
    bool ListingIsComplete = false);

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

/// <summary>Reuso de respuestas de una fuente (ADR-009, SRC-014).</summary>
/// <param name="FreshFor">Antigüedad hasta la que se reusa la última respuesta sin volver a llamar (mayor que cero).</param>
/// <param name="MaxAge">
/// Antigüedad máxima que permiten los términos: una respuesta más vieja no se usa ni de respaldo, y las
/// ofertas guardadas sin confirmar en ese plazo se retiran. <c>null</c> si los términos no fijan límite.
/// </param>
public sealed record CachePolicy(TimeSpan FreshFor, TimeSpan? MaxAge);

/// <summary>Términos de la consulta de estado de una fuente (SRC-016, ADR-011).</summary>
/// <param name="BatchSize">Máximo de ids por petición (mayor que cero).</param>
/// <param name="RateLimit">Límite propio de la consulta, separado del de la búsqueda.</param>
/// <param name="AvoidMinuteZero">Los términos piden no iniciar la pasada en el minuto 00 de la hora.</param>
public sealed record StatusCheckPolicy(int BatchSize, RateLimitPolicy RateLimit, bool AvoidMinuteZero);

/// <summary>Atribución que exigen los términos de una fuente.</summary>
/// <param name="Text">Texto a mostrar, por ejemplo "Ofertas de Remote OK".</param>
/// <param name="Url">Enlace de vuelta a la fuente.</param>
public sealed record Attribution(string Text, Uri Url);
