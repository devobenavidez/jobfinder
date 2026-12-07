using System.Text.Json;
using FluentValidation.Results;

namespace JobFinder.Modules.Profiles.Definition;

/// <summary>Errores de validación con el nombre del campo tal como aparece en el JSON (camelCase).</summary>
public static class ProfileValidation
{
    /// <summary>Agrupa los errores por campo: <c>minSalary.currency</c>, <c>sources[1]</c>…</summary>
    public static Dictionary<string, string[]> Errors(ValidationResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return result.Errors
            .GroupBy(e => JsonPath(e.PropertyName), StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).Distinct(StringComparer.Ordinal).ToArray(), StringComparer.Ordinal);
    }

    private static string JsonPath(string propertyName) =>
        string.Join('.', propertyName.Split('.').Select(segment =>
        {
            int bracket = segment.IndexOf('[', StringComparison.Ordinal);
            return bracket < 0
                ? JsonNamingPolicy.CamelCase.ConvertName(segment)
                : JsonNamingPolicy.CamelCase.ConvertName(segment[..bracket]) + segment[bracket..];
        }));
}
