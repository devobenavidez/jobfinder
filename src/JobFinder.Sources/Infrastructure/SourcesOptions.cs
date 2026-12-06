namespace JobFinder.Sources.Infrastructure;

/// <summary>Configuración de la sección <c>Sources</c>, validada al arrancar.</summary>
public sealed partial class SourcesOptions
{
    /// <summary>Nombre de la sección de configuración.</summary>
    public const string SectionName = "Sources";

    /// <summary>
    /// <c>User-Agent</c> de todas las llamadas a fuentes: genérico, sin datos personales ni URL que
    /// identifique a quien lo usa (SRC-011). Solo tokens <c>Nombre/versión</c>.
    /// </summary>
    public string UserAgent { get; set; } = "JobFinder/0.1";

    /// <summary>
    /// Solo tokens de producto <c>Nombre/versión</c> separados por espacios: sin comentarios entre
    /// paréntesis, correos, URL ni dominios (el nombre no admite puntos; la versión es numérica con
    /// sufijo opcional, como <c>0.2-beta</c>). Límite: un nombre que sea un usuario
    /// (<c>alguien/1.0</c>) no se puede detectar; el valor por defecto es <c>JobFinder/0.1</c>.
    /// </summary>
    internal static bool IsValidUserAgent(string? userAgent) =>
        userAgent is not null && ProductTokens().IsMatch(userAgent);

    [System.Text.RegularExpressions.GeneratedRegex(@"^[A-Za-z][A-Za-z0-9-]*/[0-9]+(?:\.[0-9]+)*(?:-[A-Za-z0-9]+)*(?: [A-Za-z][A-Za-z0-9-]*/[0-9]+(?:\.[0-9]+)*(?:-[A-Za-z0-9]+)*)*\z")]
    private static partial System.Text.RegularExpressions.Regex ProductTokens();
}
