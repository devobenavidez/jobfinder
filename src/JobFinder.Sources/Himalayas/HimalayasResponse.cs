using System.Text.Json.Serialization;

namespace JobFinder.Sources.Himalayas;

/// <summary>Respuesta de <c>GET /jobs/api/search</c> (https://himalayas.app/docs/remote-jobs-api).</summary>
/// <param name="TotalCount">Total estimado; Himalayas avisa que puede exagerar.</param>
/// <param name="Jobs">Ofertas de la página (máximo 20).</param>
public sealed record HimalayasResponse(int? TotalCount, IReadOnlyList<HimalayasJob?>? Jobs);

/// <summary>Una oferta de Himalayas, tal como la documenta su OpenAPI.</summary>
/// <param name="Id">Campo <c>guid</c>: URL canónica de la oferta en Himalayas; id estable.</param>
/// <param name="Title">Título.</param>
/// <param name="CompanyName">Empresa.</param>
/// <param name="CompanySlug">Slug de la empresa en Himalayas.</param>
/// <param name="EmploymentType"><c>Full Time</c>, <c>Contractor</c>…</param>
/// <param name="MinSalary">Mínimo en el periodo de <paramref name="SalaryPeriod"/>.</param>
/// <param name="MaxSalary">Máximo en el periodo de <paramref name="SalaryPeriod"/>.</param>
/// <param name="SalaryPeriod"><c>hourly</c>, <c>weekly</c>, <c>fortnightly</c>, <c>monthly</c> o <c>annual</c>.</param>
/// <param name="Currency">ISO 4217; puede venir sin montos (moneda preferida de la empresa).</param>
/// <param name="Seniority">Uno o más de <c>Entry-level</c>, <c>Mid-level</c>, <c>Senior</c>, <c>Manager</c>, <c>Director</c>, <c>Executive</c>.</param>
/// <param name="LocationRestrictions">Nombres de país en inglés; vacío = abierta a todo el mundo.</param>
/// <param name="TimezoneRestrictions">Desfases UTC en horas; vacío = sin restricción.</param>
/// <param name="Description">Descripción en HTML.</param>
/// <param name="PubDate">Segundos Unix de la última actualización.</param>
/// <param name="ExpiryDate">Segundos Unix del último día publicada.</param>
/// <param name="ApplicationLink">Enlace para aplicar; los términos exigen usarlo sin cambios.</param>
public sealed record HimalayasJob(
    [property: JsonPropertyName("guid")] string? Id,
    string? Title,
    string? CompanyName,
    string? CompanySlug,
    string? EmploymentType,
    decimal? MinSalary,
    decimal? MaxSalary,
    string? SalaryPeriod,
    string? Currency,
    IReadOnlyList<string?>? Seniority,
    IReadOnlyList<string?>? LocationRestrictions,
    IReadOnlyList<decimal>? TimezoneRestrictions,
    string? Description,
    long? PubDate,
    long? ExpiryDate,
    string? ApplicationLink);
