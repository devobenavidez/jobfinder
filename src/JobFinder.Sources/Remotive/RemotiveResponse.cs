using System.Text.Json.Serialization;

namespace JobFinder.Sources.Remotive;

/// <summary>Respuesta de <c>GET /api/remote-jobs</c> (https://github.com/remotive-com/remote-jobs-api).</summary>
/// <param name="JobCount">Ofertas en la respuesta.</param>
/// <param name="Jobs">Ofertas activas, publicadas con 24 h de retraso.</param>
/// <param name="TotalJobCount">Total de la categoría; igual a JobCount si la respuesta está completa (ADR-011).</param>
public sealed record RemotiveResponse(
    [property: JsonPropertyName("job-count")] int? JobCount,
    IReadOnlyList<RemotiveJob?>? Jobs,
    [property: JsonPropertyName("total-job-count")] int? TotalJobCount = null);

/// <summary>Una oferta de Remotive.</summary>
/// <param name="Id">Id numérico estable.</param>
/// <param name="Url">Página de la oferta en Remotive; los términos exigen enlazarla.</param>
/// <param name="Title">Título.</param>
/// <param name="CompanyName">Empresa.</param>
/// <param name="Category">Categoría.</param>
/// <param name="Tags">Etiquetas.</param>
/// <param name="JobType"><c>full_time</c>, <c>contract</c>, <c>part_time</c>, <c>freelance</c>, <c>internship</c>; a menudo vacío.</param>
/// <param name="PublicationDate">Fecha ISO 8601 sin zona horaria.</param>
/// <param name="CandidateRequiredLocation">Países, regiones y zonas horarias separados por comas.</param>
/// <param name="Salary">Texto libre ("$57K - $67K", "$14/hour"…); vacío si no hay.</param>
/// <param name="Description">Descripción en HTML.</param>
public sealed record RemotiveJob(
    long? Id,
    string? Url,
    string? Title,
    [property: JsonPropertyName("company_name")] string? CompanyName,
    string? Category,
    IReadOnlyList<string?>? Tags,
    [property: JsonPropertyName("job_type")] string? JobType,
    [property: JsonPropertyName("publication_date")] string? PublicationDate,
    [property: JsonPropertyName("candidate_required_location")] string? CandidateRequiredLocation,
    string? Salary,
    string? Description);
