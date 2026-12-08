namespace JobFinder.Sources.Abstractions;

/// <summary>Oferta normalizada. Lo desconocido es <c>null</c> o vacío, nunca supuesto (SRC-001).</summary>
/// <param name="SourceId">Id de la fuente (lo fija la clase base).</param>
/// <param name="ExternalId">Id de la oferta en la fuente; único dentro de una respuesta (SRC-003).</param>
/// <param name="Title">Título.</param>
/// <param name="Company">Empresa.</param>
/// <param name="ApplyUrl">URL donde se aplica: absoluta y https; el ATS directo si existe (SRC-002).</param>
/// <param name="DetailUrl">Página de la oferta en el agregador, si es distinta.</param>
/// <param name="DescriptionText">Descripción en texto plano, sin HTML (SRC-005).</param>
/// <param name="Mode">Modalidad; <see cref="WorkMode.Unknown"/> si la fuente no lo dice.</param>
/// <param name="AllowedCountries">Países ISO alfa-2 desde donde se puede postular; vacío = desconocido (SRC-004).</param>
/// <param name="AllowedRegions">Regiones del vocabulario de <see cref="Regions"/>; vacío = desconocido.</param>
/// <param name="Salary">Salario, si la fuente lo informa.</param>
/// <param name="Seniority">Seniority, si la fuente lo informa.</param>
/// <param name="PublishedAt">Fecha de publicación, si la fuente la informa.</param>
/// <param name="Extra">Datos propios de la fuente que no tienen campo en el contrato.</param>
/// <param name="ExpiresAt">Vencimiento de la oferta, solo si la API de la fuente lo da (SRC-015, ADR-011).</param>
public sealed record JobPosting(
    string SourceId,
    string ExternalId,
    string Title,
    string Company,
    Uri ApplyUrl,
    Uri? DetailUrl,
    string DescriptionText,
    WorkMode Mode,
    IReadOnlyList<string> AllowedCountries,
    IReadOnlyList<string> AllowedRegions,
    SalaryRange? Salary,
    Seniority? Seniority,
    DateTimeOffset? PublishedAt,
    IReadOnlyDictionary<string, string> Extra,
    DateTimeOffset? ExpiresAt = null);

/// <summary>Modalidad de trabajo.</summary>
public enum WorkMode
{
    /// <summary>La fuente no lo dice.</summary>
    Unknown = 0,
    /// <summary>Remoto.</summary>
    Remote,
    /// <summary>Híbrido.</summary>
    Hybrid,
    /// <summary>Presencial.</summary>
    Onsite,
}

/// <summary>Nivel de experiencia.</summary>
public enum Seniority
{
    /// <summary>Práctica o pasantía.</summary>
    Intern,
    /// <summary>Junior.</summary>
    Junior,
    /// <summary>Semi senior.</summary>
    Mid,
    /// <summary>Senior.</summary>
    Senior,
    /// <summary>Lead, staff o principal.</summary>
    Lead,
}

/// <summary>Rango salarial tal como lo informa la fuente; sin conversión de moneda.</summary>
/// <param name="Min">Mínimo, si se informa.</param>
/// <param name="Max">Máximo, si se informa.</param>
/// <param name="Currency">Código ISO 4217, si se informa.</param>
/// <param name="Period">Periodo del monto.</param>
public sealed record SalaryRange(decimal? Min, decimal? Max, string? Currency, SalaryPeriod Period);

/// <summary>Periodo al que corresponde un salario.</summary>
public enum SalaryPeriod
{
    /// <summary>La fuente no lo dice.</summary>
    Unknown = 0,
    /// <summary>Por hora.</summary>
    Hour,
    /// <summary>Por mes.</summary>
    Month,
    /// <summary>Por año.</summary>
    Year,
}
