using System.Collections.Frozen;
using JobFinder.Sources.Abstractions;

namespace JobFinder.Sources.Infrastructure;

/// <summary>
/// Nombres de región en inglés de las fuentes → vocabulario cerrado de <see cref="Regions"/> (SRC-004).
/// Solo regiones con equivalente exacto; lo demás no se adivina y el adaptador lo quita (SRC-001).
/// </summary>
internal static class RegionNames
{
    private static readonly FrozenDictionary<string, string> ByName = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["Anywhere"] = Regions.Worldwide, // Jobicy: "Anywhere is returned when no region is specified"
        ["Worldwide"] = Regions.Worldwide,
        ["Americas"] = Regions.Americas,
        ["LATAM"] = Regions.Latam,
        ["Latin America"] = Regions.Latam,
        ["North America"] = Regions.NorthAmerica,
        ["Europe"] = Regions.Europe,
        ["EMEA"] = Regions.Emea,
        ["APAC"] = Regions.Apac,
    }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    /// <summary>Región del vocabulario para <paramref name="name"/>; <c>null</c> si no tiene equivalente.</summary>
    internal static string? ToRegion(string? name) =>
        name is not null && ByName.TryGetValue(name.Trim(), out string? region) ? region : null;
}
