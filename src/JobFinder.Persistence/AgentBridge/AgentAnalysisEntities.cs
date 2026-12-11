namespace JobFinder.Persistence.AgentBridge;

/// <summary>
/// Estado de una fila de <c>agent_analyses</c> (JF-007, AGT-003/005). Valores en inglés para la
/// BD; el frontend traduce a "Pendiente / Listo / Rechazado".
/// </summary>
public enum AgentAnalysisStatus
{
    /// <summary>Pedido escrito al inbox; esperando al agente.</summary>
    Pending,

    /// <summary>Resultado validado contra el esquema de la plantilla y guardado.</summary>
    Completed,

    /// <summary>Resultado del agente no pasó el esquema; el archivo quedó en <c>rejected/</c>.</summary>
    Rejected,
}

/// <summary>
/// Análisis de encaje del agente para un <c>(grupo, perfil-versión, plantilla-versión)</c>
/// (JF-007, AGT-005). Dato del usuario: solo se borra con acción explícita (AGT-006, AGT-009).
/// </summary>
public sealed class AgentAnalysis
{
    public Guid Id { get; set; }

    /// <summary>Grupo de la oferta (JOB-007). No hay FK a <c>job_postings</c>, que JOB-011 retira.</summary>
    public Guid GroupId { get; set; }

    /// <summary>Perfil al que se asoció el pedido (ADR-008 + <see cref="ProfileVersion"/>).</summary>
    public Guid ProfileId { get; set; }

    /// <summary>Número de versión del perfil vigente cuando se pidió el análisis (AGT-004).</summary>
    public int ProfileVersion { get; set; }

    /// <summary>Plantilla usada (<c>match.v1</c>…). Versiona como ADR-008 + ADR-012.</summary>
    public string TemplateVersion { get; set; } = string.Empty;

    /// <summary>SHA-256 del cuerpo del prompt (AGT-001; ver <em>Enmiendas</em> de JF-007).</summary>
    public string PromptSha256 { get; set; } = string.Empty;

    public AgentAnalysisStatus Status { get; set; }

    /// <summary><c>jsonb</c> con el <c>AgentAnalysisResult</c> validado cuando <c>Completed</c>.</summary>
    public string? ResultJson { get; set; }

    /// <summary>Por qué el resultado fue rechazado (AGT-003). <c>null</c> si no es <c>Rejected</c>.</summary>
    public string? RejectedReason { get; set; }

    public DateTimeOffset RequestedAt { get; set; }

    public DateTimeOffset? CompletedAt { get; set; }

    /// <summary><c>xmin</c> de Postgres como token de concurrencia.</summary>
    public uint Version { get; set; }
}
