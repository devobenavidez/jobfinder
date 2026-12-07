using JobFinder.Modules.Jobs.Matching;
using JobFinder.Sources.Abstractions;

namespace JobFinder.Modules.Jobs;

/// <summary>Cómo le fue a una fuente en una ejecución (JOB-001, JOB-010).</summary>
public enum SourceRunState
{
    /// <summary>Se llamó y respondió.</summary>
    Queried,

    /// <summary>No se llamó: su última respuesta era reciente (<c>FreshFor</c>).</summary>
    Cached,

    /// <summary>Limitada; si hay <c>DataFetchedAt</c>, se usó su última respuesta guardada.</summary>
    Limited,

    /// <summary>Falló; si hay <c>DataFetchedAt</c>, se usó su última respuesta guardada.</summary>
    Failed,
}

/// <param name="SourceId">Id de la fuente.</param>
/// <param name="SourceName">Nombre para mostrar.</param>
/// <param name="State">Qué pasó.</param>
/// <param name="Postings">Ofertas que aportó (antes de filtrar).</param>
/// <param name="DataFetchedAt">Cuándo se obtuvieron los datos usados, si no son de ahora.</param>
/// <param name="LimitedUntil">Hasta cuándo está limitada, si lo está.</param>
public sealed record SourceRunStatus(
    string SourceId, string SourceName, SourceRunState State, int Postings, DateTimeOffset? DataFetchedAt, DateTimeOffset? LimitedUntil);

/// <summary>Resumen de una ejecución.</summary>
public sealed record RunSummary(
    Guid Id, Guid ProfileId, int ProfileVersion, DateTimeOffset StartedAt, DateTimeOffset FinishedAt,
    int Total, int New, IReadOnlyList<SourceRunStatus> Sources);

/// <summary>Una oferta de una fuente dentro de un grupo, con su propio enlace y sus datos tal como llegaron (JOB-008).</summary>
/// <remarks>
/// <c>ContentExpires</c>: la fuente fija una antigüedad máxima (JOB-011); al marcarla como postulada,
/// el usuario confirma título y empresa, que pasan a ser su dato (APP-007, ADR-010).
/// 
/// <c>Seniority</c> va como texto (el nombre del enum): un <c>Seniority?</c> volvería nulable el enum
/// compartido en el OpenAPI y, con él, las seniorities del perfil en el cliente generado.
/// </remarks>
public sealed record PostingLink(
    string SourceId, string SourceName, string ExternalId, string Title, string Company, Uri ApplyUrl, Uri? DetailUrl,
    WorkMode Mode, IReadOnlyList<string> Countries, IReadOnlyList<string> Regions, SalaryRange? Salary,
    string? Seniority, DateTimeOffset? PublishedAt, bool ContentExpires = false);

/// <summary>Postulación de un grupo, para la insignia "Postulada (Estado)" (APP-008).</summary>
public sealed record RunApplication(Guid Id, JobFinder.Persistence.Applications.ApplicationStatus Status);

/// <summary>Una oferta (grupo) del resultado: la primera de <see cref="Postings"/> es la de mejor puntaje.</summary>
public sealed record RunResultItem(
    Guid GroupId, int Score, IReadOnlyList<ScoreFactor> Factors, bool EligibilityConfirmed, bool IsNew,
    DateTimeOffset FirstSeenAt, IReadOnlyList<PostingLink> Postings, RunApplication? Application = null);

/// <summary>Ejecución con sus resultados, ordenados por puntaje.</summary>
public sealed record RunDetail(RunSummary Run, IReadOnlyList<RunResultItem> Results);
