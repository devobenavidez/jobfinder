namespace JobFinder.Persistence.Jobs;

/// <summary>
/// Oferta de una fuente, guardada por <c>(fuente, id externo)</c> (JF-005). <see cref="Data"/> es la
/// oferta tal como la entregó la fuente (JOB-008: cada fuente conserva sus datos), en <c>jsonb</c>.
/// </summary>
public sealed class StoredPosting
{
    public Guid Id { get; set; }

    public string SourceId { get; set; } = string.Empty;

    public string ExternalId { get; set; } = string.Empty;

    /// <summary>Grupo de la misma oferta en varias fuentes (JOB-007).</summary>
    public Guid GroupId { get; set; }

    /// <summary>URL para aplicar normalizada (JOB-007).</summary>
    public string NormalizedApplyUrl { get; set; } = string.Empty;

    /// <summary>Empresa + título normalizados (JOB-007).</summary>
    public string CompanyTitleKey { get; set; } = string.Empty;

    public DateTimeOffset? PublishedAt { get; set; }

    /// <summary>La oferta (<c>JobPosting</c>) en JSON.</summary>
    public string Data { get; set; } = string.Empty;

    public DateTimeOffset FirstSeenAt { get; set; }

    /// <summary>Última vez que la fuente la devolvió (JOB-011: retiro por <c>MaxAge</c>).</summary>
    public DateTimeOffset LastConfirmedAt { get; set; }

    /// <summary>Vencimiento que dio la fuente (SRC-015).</summary>
    public DateTimeOffset? ExpiresAt { get; set; }

    /// <summary>Cuándo se dio por cerrada (JOB-016, ADR-011); <c>null</c> si está abierta. Se puede reabrir.</summary>
    public DateTimeOffset? ClosedAt { get; set; }

    /// <summary>Por qué se cerró.</summary>
    public ClosureReason? ClosedBy { get; set; }
}

/// <summary>Cómo se supo que una oferta cerró (JOB-016, ADR-011). Solo con datos de la API.</summary>
public enum ClosureReason
{
    /// <summary>Pasó su <c>ExpiresAt</c>.</summary>
    Expired,

    /// <summary>La consulta de estado de la fuente la dio por cerrada.</summary>
    Source,

    /// <summary>Faltó en una respuesta completa de una fuente con <c>ListingIsComplete</c>.</summary>
    Absent,
}

/// <summary>Empresa bloqueada, global (JOB-012). Se compara por nombre normalizado.</summary>
public sealed class BlockedCompany
{
    public Guid Id { get; set; }

    /// <summary>Nombre normalizado (como JOB-007): único.</summary>
    public string CompanyKey { get; set; } = string.Empty;

    /// <summary>Nombre tal como lo escribió o eligió el usuario.</summary>
    public string CompanyName { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>
/// Oferta (grupo) oculta, global (JOB-013). No guarda contenido de la oferta: lo que se muestra en la
/// lista se lee vivo y respeta el retiro de JOB-011.
/// </summary>
public sealed class HiddenGroup
{
    public Guid GroupId { get; set; }

    /// <summary>Motivo opcional del usuario.</summary>
    public string? Reason { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>Última pasada de la consulta de estado de una fuente (SRC-016): una por hora como máximo.</summary>
public sealed class SourceStatusPass
{
    public string SourceId { get; set; } = string.Empty;

    public DateTimeOffset LastStartedAt { get; set; }
}

/// <summary>
/// Qué grupo es cada oferta de una fuente (JOB-009): sobrevive al retiro de JOB-011, así lo que se
/// retira y vuelve cae en su grupo y no sale como nuevo. Guarda solo un hash de
/// <c>(fuente, id externo)</c>: el id de Get on Board es un slug con título y empresa, y su contenido
/// no puede quedar más de 24 h (T&amp;C §7.1, ADR-009).
/// </summary>
public sealed class PostingIdentity
{
    /// <summary>Expresión SQL que calcula <see cref="Key"/> igual que <see cref="KeyOf"/> (la usa la migración).</summary>
    public const string KeySql = "encode(sha256(convert_to(source_id || '|' || external_id, 'UTF8')), 'hex')";

    /// <summary>sha256 en hexadecimal de <c>fuente|id externo</c>.</summary>
    public string Key { get; set; } = string.Empty;

    public Guid GroupId { get; set; }

    public static string KeyOf(string sourceId, string externalId) =>
        Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes($"{sourceId}|{externalId}")));
}

/// <summary>Última respuesta buena de una fuente para una consulta (JOB-010).</summary>
public sealed class SourceResponse
{
    public string SourceId { get; set; } = string.Empty;

    /// <summary>sha256 del <c>SourceQuery</c> en forma canónica.</summary>
    public string QueryHash { get; set; } = string.Empty;

    public DateTimeOffset FetchedAt { get; set; }

    /// <summary>Ofertas ya validadas por la clase base, en JSON.</summary>
    public string Postings { get; set; } = string.Empty;
}

/// <summary>Una ejecución de búsqueda de un perfil (JOB-001).</summary>
public sealed class SearchRun
{
    public Guid Id { get; set; }

    public Guid ProfileId { get; set; }

    public int ProfileVersion { get; set; }

    public DateTimeOffset StartedAt { get; set; }

    public DateTimeOffset FinishedAt { get; set; }

    /// <summary>Estado de cada fuente consultada, en JSON.</summary>
    public string Sources { get; set; } = string.Empty;

    public List<SearchRunResult> Results { get; } = [];
}

/// <summary>Una oferta (grupo) en el resultado de una ejecución, con el puntaje que se calculó entonces.</summary>
public sealed class SearchRunResult
{
    public Guid RunId { get; set; }

    public Guid GroupId { get; set; }

    /// <summary>Ofertas del grupo que entraron en esta ejecución.</summary>
    public List<Guid> PostingIds { get; set; } = [];

    /// <summary>
    /// Enlace de cada oferta tal como quedó en esta ejecución, por id de oferta, en JSON. Solo de
    /// fuentes sin <c>MaxAge</c>: lo de Get on Board se lee vivo y se retira (JOB-011).
    /// </summary>
    public string Snapshot { get; set; } = "{}";

    public int Score { get; set; }

    /// <summary>Factores del puntaje (JOB-006), en JSON.</summary>
    public string Factors { get; set; } = string.Empty;

    public bool EligibilityConfirmed { get; set; }

    public bool IsNew { get; set; }
}

/// <summary>Primera vez que un perfil vio un grupo (JOB-009).</summary>
public sealed class ProfileSeenGroup
{
    public Guid ProfileId { get; set; }

    public Guid GroupId { get; set; }

    public DateTimeOffset FirstSeenAt { get; set; }
}
