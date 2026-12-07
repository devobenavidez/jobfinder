namespace JobFinder.Persistence.Applications;

/// <summary>Estado de una postulación (APP-004). El orden importa: solo se avanza.</summary>
public enum ApplicationStatus
{
    /// <summary>Inicial.</summary>
    Applied,

    /// <summary>Contactaron, entrevistas o pruebas.</summary>
    InProcess,

    /// <summary>Hicieron una oferta.</summary>
    Offer,

    /// <summary>Final: el usuario aceptó.</summary>
    Accepted,

    /// <summary>Final: la empresa dijo que no.</summary>
    Rejected,

    /// <summary>Final: el usuario desistió.</summary>
    Withdrawn,
}

/// <summary>De dónde salió la postulación.</summary>
public enum ApplicationOrigin
{
    /// <summary>"Marcar como postulada" desde un resultado (APP-001).</summary>
    Search,

    /// <summary>Registrada a mano (APP-002).</summary>
    Manual,
}

/// <summary>Qué registra un evento del historial.</summary>
public enum ApplicationEventKind
{
    /// <summary>Alta de la postulación.</summary>
    Created,

    /// <summary>Cambio de estado (APP-004).</summary>
    Status,

    /// <summary>Nota agregada a mano (APP-003).</summary>
    Note,

    /// <summary>"Reabrir" un estado final (APP-004).</summary>
    Reopen,
}

/// <summary>
/// Postulación (JF-006, ADR-010). Dato del usuario: nunca se archiva ni se elimina sola (APP-006).
/// Apunta al grupo de la oferta, sin clave foránea a <c>job_postings</c>, que JOB-011 retira.
/// </summary>
public sealed class Application
{
    public Guid Id { get; set; }

    public ApplicationOrigin Origin { get; set; }

    /// <summary>Grupo de la oferta (JOB-007); <c>null</c> en las manuales. Uno por grupo (APP-001).</summary>
    public Guid? GroupId { get; set; }

    /// <summary>Id de la fuente registrada; <c>null</c> en las manuales.</summary>
    public string? SourceId { get; set; }

    /// <summary>Nombre de la fuente (en las manuales, texto libre: "LinkedIn").</summary>
    public string? SourceName { get; set; }

    public string? ApplyUrl { get; set; }

    /// <summary>Título confirmado por el usuario (APP-007): su dato.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Empresa confirmada por el usuario (APP-007): su dato.</summary>
    public string Company { get; set; } = string.Empty;

    public Guid? ProfileId { get; set; }

    public int? ProfileVersion { get; set; }

    public string? CvLabel { get; set; }

    public DateTimeOffset AppliedAt { get; set; }

    public ApplicationStatus Status { get; set; }

    /// <summary>Último cambio que cuenta para "Sin respuesta": estado o nota (APP-003).</summary>
    public DateTimeOffset LastActivityAt { get; set; }

    /// <summary><c>null</c> = activa (APP-005).</summary>
    public DateTimeOffset? ArchivedAt { get; set; }

    /// <summary>
    /// Contenido de la oferta en JSON (<c>jsonb</c>): completo si la fuente no fija <c>MaxAge</c>, o la
    /// descripción pegada por el usuario en las manuales. <c>null</c> si la fuente fija <c>MaxAge</c>.
    /// </summary>
    public string? Snapshot { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>
    /// <c>xmin</c> de Postgres como token de concurrencia: dos cambios a la vez sobre la misma
    /// postulación no se aplican los dos (el historial alimenta "Reabrir").
    /// </summary>
    public uint Version { get; set; }

    public List<ApplicationEvent> Events { get; } = [];
}

/// <summary>Un cambio del historial (APP-004). No se edita: "Reabrir" lo lee.</summary>
public sealed class ApplicationEvent
{
    public Guid Id { get; set; }

    public Guid ApplicationId { get; set; }

    public DateTimeOffset At { get; set; }

    public ApplicationEventKind Kind { get; set; }

    public ApplicationStatus? FromStatus { get; set; }

    public ApplicationStatus? ToStatus { get; set; }

    public string? Note { get; set; }
}
