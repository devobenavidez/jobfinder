using JobFinder.Modules.Profiles.Definition;
using JobFinder.Sources.Abstractions;

namespace JobFinder.Modules.AgentBridge;

/// <summary>
/// Puerto del puente al agente (ADR-004 + JF-007). Hoy lo implementa <c>FileAgentBridge</c>
/// usando archivos en <c>agent/inbox</c>; mañana podría implementarse contra la API de Claude
/// sin tocar los módulos consumidores (fuera de alcance). La lectura de resultados vive en
/// <see cref="AgentResultProcessor"/>, no en este puerto.
/// </summary>
public interface IAgentBridge
{
    /// <summary>
    /// Escribe el prompt del análisis al inbox con rutas absolutas y devuelve su referencia
    /// (hash del cuerpo + camino del archivo). No toca la base de datos.
    /// </summary>
    Task<AgentRequestRef> ExportAsync(AgentRequest request, CancellationToken cancellationToken);
}

/// <summary>
/// Datos necesarios para generar el prompt determinista (AGT-001). El perfil y las fuentes se
/// pasan ya "congelados" por el handler: el prompt es snapshot autocontenido (AGT-010).
/// </summary>
public sealed record AgentRequest(
    Guid AnalysisId,
    Guid GroupId,
    ProfileDefinition Profile,
    int ProfileVersion,
    IReadOnlyList<JobPosting> Sources);

/// <summary>Referencia al prompt escrito: dónde quedó y qué hash tiene el cuerpo.</summary>
public sealed record AgentRequestRef(
    Guid AnalysisId,
    string TemplateVersion,
    string PromptPath,
    string ResultPath,
    string DonePath,
    string BodySha256);
