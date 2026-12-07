using System.ComponentModel;
using JobFinder.Sources.Abstractions;

namespace JobFinder.Modules.Profiles.Definition;

/// <summary>
/// Definición de un perfil de búsqueda (ADR-008): fuente de verdad del JSON Schema
/// <c>agent/schemas/profile.v1.schema.json</c>. Cada versión del perfil guarda una entera.
/// Lo opcional que se deja vacío no filtra.
/// </summary>
[Description("Perfil de búsqueda de Selrole. Lo que el CV o el usuario no dicen se deja vacío o null: no se inventa.")]
public sealed record ProfileDefinition
{
    /// <summary>Versión vigente del esquema.</summary>
    public const int CurrentSchemaVersion = 1;

    [Description("Versión del esquema de esta definición. Siempre 1 en esta versión.")]
    public int SchemaVersion { get; init; } = CurrentSchemaVersion;

    [Description("Nombre del perfil, único entre los perfiles activos. Ej.: \".NET backend remoto\".")]
    public string Name { get; init; } = string.Empty;

    [Description("Etiqueta del CV que se usa con este perfil (solo texto; no es el archivo). Ej.: \"CV-2026-dotnet-v3\".")]
    public string? CvLabel { get; init; }

    [Description("Palabras clave de búsqueda. Hace falta al menos una palabra clave o un término de título.")]
    public IReadOnlyList<string> Keywords { get; init; } = [];

    [Description("Términos que deben aparecer en el título de la oferta. Ej.: \"Senior\", \"Architect\".")]
    public IReadOnlyList<string> TitleTerms { get; init; } = [];

    [Description("Palabras que descartan una oferta si aparecen.")]
    public IReadOnlyList<string> ExcludedTerms { get; init; } = [];

    [Description("Idiomas aceptados de la oferta, ISO 639-1 en minúsculas. Vacío = cualquiera.")]
    public IReadOnlyList<string> Languages { get; init; } = [];

    [Description("Solo ofertas publicadas en los últimos N días. null = sin límite.")]
    public int? PublishedWithinDays { get; init; }

    [Description("País de residencia, ISO 3166-1 alfa-2 en mayúsculas. Ej.: \"CO\".")]
    public string ResidenceCountry { get; init; } = string.Empty;

    [Description("Regiones desde las que se acepta postular. Vacío = no filtra.")]
    public IReadOnlyList<string> AcceptedRegions { get; init; } = [];

    [Description("Modalidades aceptadas. Vacío = cualquiera.")]
    public IReadOnlyList<WorkMode> WorkModes { get; init; } = [];

    [Description("Seniorities aceptadas. Vacío = cualquiera.")]
    public IReadOnlyList<Seniority> Seniorities { get; init; } = [];

    [Description("Salario mínimo aceptado. null = no filtra. Nunca se infiere de un CV.")]
    public MinSalary? MinSalary { get; init; }

    [Description("Ids de las fuentes a consultar (ver la lista de fuentes disponibles). Vacío = todas.")]
    public IReadOnlyList<string> Sources { get; init; } = [];

    [Description("Días sin cambios para marcar una postulación \"sin respuesta\".")]
    public int StaleAfterDays { get; init; } = 21;
}

/// <summary>Salario mínimo aceptado, tal como lo expresa el usuario; sin conversión de moneda.</summary>
[Description("Salario mínimo aceptado.")]
public sealed record MinSalary
{
    [Description("Monto mínimo, mayor que cero.")]
    public decimal Amount { get; init; }

    [Description("Moneda ISO 4217 en mayúsculas. Ej.: \"USD\".")]
    public string Currency { get; init; } = string.Empty;

    [Description("Periodo del monto.")]
    public SalaryPeriod Period { get; init; } = SalaryPeriod.Year;
}
