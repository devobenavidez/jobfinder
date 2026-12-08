using JobFinder.Persistence.Applications;
using JobFinder.Sources.Abstractions;

namespace JobFinder.Modules.Applications;

/// <summary>
/// "Marcar como postulada" desde el enlace de una fuente en un resultado (APP-001). <c>Title</c> y
/// <c>Company</c> son los que el usuario confirmó; obligatorios si la fuente fija antigüedad máxima
/// (APP-007), y si no, opcionales (se toman de la oferta).
/// </summary>
public sealed record MarkAppliedRequest(Guid RunId, Guid GroupId, string SourceId, string ExternalId, string? Title, string? Company);

/// <summary>Postulación registrada a mano (APP-002).</summary>
public sealed record ManualApplicationRequest(
    string? Title, string? Company, DateOnly? AppliedOn, Uri? ApplyUrl, string? SourceName, string? CvLabel, Guid? ProfileId, string? Description);

/// <summary>Cambio de estado con nota opcional (APP-004).</summary>
public sealed record ChangeStatusRequest(ApplicationStatus? Status, string? Note);

/// <summary>Nota agregada a mano (APP-003).</summary>
public sealed record AddNoteRequest(string? Note);

/// <summary>Corrección de datos propios: lo que llega se cambia, lo nulo se deja (no reinicia el reloj, APP-003).</summary>
public sealed record UpdateApplicationRequest(string? Title, string? Company, string? CvLabel);

/// <summary>Contenido de la oferta guardado o leído vivo (APP-007).</summary>
/// <remarks><c>Mode</c> y <c>Seniority</c> van como texto, igual que en <c>PostingLink</c>.</remarks>
public sealed record ApplicationContent(
    string? Title, string? Company, string? Description, string? Mode, IReadOnlyList<string> Countries, IReadOnlyList<string> Regions,
    SalaryRange? Salary, string? Seniority, Uri? DetailUrl, DateTimeOffset? PublishedAt);

/// <summary>Postulación en la lista (ordenada por último cambio).</summary>
/// <remarks><c>Closed</c>: la oferta desde la que se postuló cerró en su fuente (APP-009); solo informa.</remarks>
public sealed record ApplicationSummary(
    Guid Id, ApplicationOrigin Origin, string Title, string Company, string? SourceName, ApplicationStatus Status,
    DateTimeOffset AppliedAt, DateTimeOffset LastActivityAt, int DaysSinceActivity, bool Stale, bool Archived, Guid? ProfileId,
    ClosedNotice? Closed = null);

/// <summary>"La oferta cerró en &lt;fuente&gt; el &lt;fecha&gt;" (APP-009, JOB-016).</summary>
public sealed record ClosedNotice(string SourceName, DateTimeOffset ClosedAt);

/// <summary>Un cambio del historial.</summary>
public sealed record ApplicationEventItem(Guid Id, DateTimeOffset At, ApplicationEventKind Kind, ApplicationStatus? FromStatus, ApplicationStatus? ToStatus, string? Note);

/// <summary>
/// Detalle: <c>Content</c> es el snapshot o el contenido vivo; si la fuente lo retiró por sus términos,
/// es nulo y <c>ContentNotice</c> lo dice (APP-007).
/// </summary>
public sealed record ApplicationDetail(
    ApplicationSummary Summary,
    Guid? GroupId,
    string? SourceId,
    Uri? ApplyUrl,
    int? ProfileVersion,
    string? ProfileName,
    string? CvLabel,
    DateTimeOffset? ArchivedAt,
    int StaleAfterDays,
    ApplicationContent? Content,
    string? ContentNotice,
    IReadOnlyList<ApplicationStatus> NextStatuses,
    bool CanReopen,
    IReadOnlyList<ApplicationEventItem> Events);
