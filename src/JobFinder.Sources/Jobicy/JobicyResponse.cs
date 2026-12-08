namespace JobFinder.Sources.Jobicy;

/// <summary>Respuesta de <c>GET /api/jobs</c> (https://jobicy.com/api/openapi.yaml).</summary>
/// <param name="Success">Falso en errores; entonces <paramref name="Jobs"/> no viene.</param>
/// <param name="JobCount">Ofertas en esta página.</param>
/// <param name="Jobs">Ofertas; vacío es un resultado válido.</param>
public sealed record JobicyResponse(bool? Success, int? JobCount, IReadOnlyList<JobicyJob?>? Jobs);

/// <summary>Una oferta de Jobicy.</summary>
/// <param name="Id">Id numérico estable.</param>
/// <param name="Url">Página de la oferta en Jobicy (sin key no trae el ATS).</param>
/// <param name="JobTitle">Título.</param>
/// <param name="CompanyName">Empresa; puede traer entidades HTML.</param>
/// <param name="CompanySlug">Slug de la empresa.</param>
/// <param name="JobIndustry">Industrias (nombres para mostrar).</param>
/// <param name="JobType">Tipos de contrato (nombres para mostrar).</param>
/// <param name="JobGeo">Elegibilidad remota: países o regiones separados por comas; <c>Anywhere</c> = sin restricción.</param>
/// <param name="JobLevelSlugs">Niveles: <c>entry-level</c>, <c>junior</c>, <c>midweight</c>, <c>senior</c>, <c>director</c>; vacío si no hay.</param>
/// <param name="JobDescription">Descripción en HTML.</param>
/// <param name="PubDate">Fecha de publicación original.</param>
/// <param name="ExpiryDate">Vencimiento, si lo hay.</param>
/// <param name="SalaryMin">Mínimo en <paramref name="SalaryCurrency"/> por <paramref name="SalaryPeriod"/>.</param>
/// <param name="SalaryMax">Máximo en <paramref name="SalaryCurrency"/> por <paramref name="SalaryPeriod"/>.</param>
/// <param name="SalaryCurrency">ISO 4217.</param>
/// <param name="SalaryPeriod"><c>hourly</c>, <c>monthly</c>, <c>yearly</c>…</param>
public sealed record JobicyJob(
    long? Id,
    string? Url,
    string? JobTitle,
    string? CompanyName,
    string? CompanySlug,
    IReadOnlyList<string?>? JobIndustry,
    IReadOnlyList<string?>? JobType,
    string? JobGeo,
    IReadOnlyList<string?>? JobLevelSlugs,
    string? JobDescription,
    DateTimeOffset? PubDate,
    DateTimeOffset? ExpiryDate,
    decimal? SalaryMin,
    decimal? SalaryMax,
    string? SalaryCurrency,
    string? SalaryPeriod);

/// <summary>Respuesta de <c>/api/jobs/status</c> (SRC-016): un estado por id pedido.</summary>
/// <param name="Jobs">Estados devueltos.</param>
public sealed record JobicyStatusResponse(IReadOnlyList<JobicyJobStatus?>? Jobs);

/// <summary>Estado de una oferta en Jobicy.</summary>
/// <param name="Id">Id de Jobicy.</param>
/// <param name="Status"><c>active</c>, <c>closed</c> o <c>unknown</c> (este último no confirma el cierre).</param>
public sealed record JobicyJobStatus(long? Id, string? Status);
