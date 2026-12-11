using JobFinder.Persistence.AgentBridge;

namespace JobFinder.Modules.AgentBridge;

/// <summary>Pedido de análisis (AGT-005). El perfil se resuelve en su versión vigente al momento.</summary>
public sealed record CreateAnalysisRequest(Guid GroupId, Guid ProfileId);

/// <summary>Resumen de un análisis para listados y respuestas de creación.</summary>
public sealed record AgentAnalysisSummary(
    Guid Id,
    Guid GroupId,
    Guid ProfileId,
    int ProfileVersion,
    string TemplateVersion,
    string PromptSha256,
    AgentAnalysisStatus Status,
    MatchVerdict? Verdict,
    string? RejectedReason,
    DateTimeOffset RequestedAt,
    DateTimeOffset? CompletedAt);

/// <summary>
/// Detalle: incluye el resultado validado si <see cref="AgentAnalysisSummary.Status"/> es
/// <c>Completed</c>, y el texto del prompt si todavía está en el inbox (<c>Pending</c>). Cuando
/// el watcher mueve el archivo al archivo, <see cref="PromptText"/> queda <c>null</c>.
/// </summary>
public sealed record AgentAnalysisDetail(
    AgentAnalysisSummary Summary,
    string? PromptText,
    AgentAnalysisResult? Result);

/// <summary>Pegado manual del resultado (AGT-011).</summary>
public sealed record PasteResultRequest(string Json);
