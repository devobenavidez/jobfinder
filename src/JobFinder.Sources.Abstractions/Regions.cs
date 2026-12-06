namespace JobFinder.Sources.Abstractions;

/// <summary>Vocabulario cerrado de regiones de <see cref="JobPosting.AllowedRegions"/> (SRC-004).</summary>
public static class Regions
{
    /// <summary>Cualquier país.</summary>
    public const string Worldwide = "WORLDWIDE";
    /// <summary>Norte, Centro y Sudamérica.</summary>
    public const string Americas = "AMERICAS";
    /// <summary>Latinoamérica.</summary>
    public const string Latam = "LATAM";
    /// <summary>Estados Unidos y Canadá.</summary>
    public const string NorthAmerica = "NORTH_AMERICA";
    /// <summary>Europa.</summary>
    public const string Europe = "EUROPE";
    /// <summary>Europa, Medio Oriente y África.</summary>
    public const string Emea = "EMEA";
    /// <summary>Asia-Pacífico.</summary>
    public const string Apac = "APAC";

    /// <summary>Todas las regiones válidas.</summary>
    public static IReadOnlySet<string> All { get; } =
        new HashSet<string>(StringComparer.Ordinal) { Worldwide, Americas, Latam, NorthAmerica, Europe, Emea, Apac };

    /// <summary>Indica si <paramref name="region"/> pertenece al vocabulario (sensible a mayúsculas).</summary>
    public static bool IsKnown(string? region) => region is not null && All.Contains(region);
}
