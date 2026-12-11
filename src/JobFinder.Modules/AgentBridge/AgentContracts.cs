using System.ComponentModel;

namespace JobFinder.Modules.AgentBridge;

/// <summary>
/// Veredicto del análisis de encaje (AGT-002). Valores en inglés en código y esquema; el frontend
/// traduce a "Fuerte / Parcial / Débil".
/// </summary>
public enum MatchVerdict
{
    /// <summary>El perfil encaja bien con la oferta.</summary>
    Strong,

    /// <summary>Encaja a medias: hay brechas relevantes pero algo cubre.</summary>
    Partial,

    /// <summary>No encaja: hay brechas que el perfil no cubre.</summary>
    Weak,
}

/// <summary>
/// Señal corta que el agente agrega al análisis (AGT-002). <c>Type</c> es una etiqueta libre en
/// kebab-case y la interpreta el frontend; <c>Message</c> es una oración en el idioma del perfil.
/// </summary>
public sealed record MatchSignal(
    [property: Description("Etiqueta corta en kebab-case en minúsculas (p. ej. 'green-flag', 'red-flag', 'mismatch-seniority').")]
    string Type,
    [property: Description("Mensaje breve en el idioma del perfil; no supera 500 caracteres.")]
    string Message);

/// <summary>
/// Resultado validado del análisis de encaje (AGT-002, AGT-003). Es lo que el agente escribe en
/// <c>agent/outbox/&lt;id&gt;.result.json</c> y lo que se guarda en <c>agent_analyses.result_json</c>.
/// El esquema <c>agent/schemas/match.v1.schema.json</c> se genera desde este record con
/// <c>JsonSchemaExporter</c> (ADR-008, ADR-012). Cambios incompatibles bump a <c>match.v2</c>.
/// </summary>
public sealed record AgentAnalysisResult(
    [property: Description("Versión de la plantilla que generó el resultado; debe ser exactamente 'match.v1'.")]
    string TemplateVersion,
    [property: Description("Veredicto global del encaje: Strong, Partial o Weak.")]
    MatchVerdict Verdict,
    [property: Description("Puntos del perfil que responden a los requisitos de la oferta; hasta 10.")]
    IReadOnlyList<string> Strengths,
    [property: Description("Requisitos de la oferta que el perfil no cubre o cubre a medias; hasta 10.")]
    IReadOnlyList<string> Gaps,
    [property: Description("Señales adicionales del análisis (tipo + mensaje corto); hasta 10.")]
    IReadOnlyList<MatchSignal> Signals);
