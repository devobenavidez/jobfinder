using System.Text.Json;
using System.Text.Json.Nodes;

namespace JobFinder.Modules.Profiles.Definition;

/// <summary>Normalización, forma canónica y diferencias entre definiciones (PRF-003, PRF-007).</summary>
public static class ProfileDefinitions
{
    /// <summary>
    /// Forma normalizada: textos sin espacios en los extremos, listas sin vacíos ni repetidos, país y
    /// moneda en mayúsculas, idiomas y fuentes en minúsculas, y las listas de valores cerrados
    /// ordenadas. Dos definiciones equivalentes quedan iguales, así "cambió o no" es estable.
    /// </summary>
    public static ProfileDefinition Normalize(ProfileDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return definition with
        {
            Name = (definition.Name ?? string.Empty).Trim(),
            CvLabel = string.IsNullOrWhiteSpace(definition.CvLabel) ? null : definition.CvLabel.Trim(),
            Keywords = Terms(definition.Keywords),
            TitleTerms = Terms(definition.TitleTerms),
            ExcludedTerms = Terms(definition.ExcludedTerms),
            Languages = Closed(definition.Languages, s => s.ToLowerInvariant()),
            ResidenceCountry = (definition.ResidenceCountry ?? string.Empty).Trim().ToUpperInvariant(),
            AcceptedRegions = Closed(definition.AcceptedRegions, s => s.ToUpperInvariant()),
            WorkModes = [.. (definition.WorkModes ?? []).Distinct().Order()],
            Seniorities = [.. (definition.Seniorities ?? []).Distinct().Order()],
            MinSalary = definition.MinSalary is null
                ? null
                : definition.MinSalary with { Currency = (definition.MinSalary.Currency ?? string.Empty).Trim().ToUpperInvariant() },
            Sources = Closed(definition.Sources, s => s.ToLowerInvariant()),
        };
    }

    /// <summary>JSON canónico de una definición ya normalizada; es lo que se guarda en <c>jsonb</c>.</summary>
    public static string ToJson(ProfileDefinition definition) => JsonSerializer.Serialize(definition, ProfileJson.Options);

    /// <summary>Lee una definición guardada.</summary>
    public static ProfileDefinition FromJson(string json) =>
        JsonSerializer.Deserialize<ProfileDefinition>(json, ProfileJson.Options)
        ?? throw new JsonException("Definición de perfil vacía.");

    /// <summary>Indica si dos definiciones normalizadas son iguales (PRF-003).</summary>
    public static bool AreEqual(ProfileDefinition left, ProfileDefinition right) =>
        string.Equals(ToJson(left), ToJson(right), StringComparison.Ordinal);

    /// <summary>Campos de primer nivel (en camelCase) que difieren entre dos definiciones (PRF-007).</summary>
    public static IReadOnlyList<string> ChangedFields(ProfileDefinition previous, ProfileDefinition current)
    {
        JsonObject before = JsonSerializer.SerializeToNode(previous, ProfileJson.Options)!.AsObject();
        JsonObject after = JsonSerializer.SerializeToNode(current, ProfileJson.Options)!.AsObject();
        return [.. after.Select(p => p.Key)
            .Union(before.Select(p => p.Key), StringComparer.Ordinal)
            .Where(key => !JsonNode.DeepEquals(before[key], after[key]))];
    }

    private static List<string> Terms(IReadOnlyList<string>? values) =>
        [.. (values ?? [])
            .Select(v => v?.Trim() ?? string.Empty)
            .Where(v => v.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)];

    private static List<string> Closed(IReadOnlyList<string>? values, Func<string, string> normalize) =>
        [.. (values ?? [])
            .Select(v => v?.Trim() ?? string.Empty)
            .Where(v => v.Length > 0)
            .Select(normalize)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)];
}
