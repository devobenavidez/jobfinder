using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace JobFinder.Modules.Jobs.Matching;

/// <summary>
/// Búsqueda de términos como palabra completa, sin mayúsculas ni tildes (JOB-005, JOB-006). El borde
/// de palabra solo se exige del lado donde el término empieza o termina en letra o número: ".NET"
/// coincide en "ASP.NET" pero no en "internet"; "Java" no coincide en "JavaScript".
/// </summary>
public static class TextMatch
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(1);

    /// <summary>Si <paramref name="text"/> contiene <paramref name="term"/> como palabra completa.</summary>
    public static bool Contains(string text, string term)
    {
        string normalizedTerm = Normalize(term);
        if (normalizedTerm.Length == 0)
        {
            return false;
        }

        string left = char.IsLetterOrDigit(normalizedTerm[0]) ? @"(?<![\p{L}\p{N}])" : string.Empty;
        string right = char.IsLetterOrDigit(normalizedTerm[^1]) ? @"(?![\p{L}\p{N}])" : string.Empty;
        return Regex.IsMatch(Normalize(text), left + Regex.Escape(normalizedTerm) + right, RegexOptions.CultureInvariant, Timeout);
    }

    /// <summary>Los términos de <paramref name="terms"/> que aparecen en <paramref name="text"/>, en su orden.</summary>
    public static IReadOnlyList<string> Found(string text, IEnumerable<string> terms) =>
        [.. terms.Where(term => Contains(text, term))];

    /// <summary>Minúsculas, sin tildes ni diacríticos y con espacios simples.</summary>
    public static string Normalize(string value)
    {
        string decomposed = (value ?? string.Empty).Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (char c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(char.ToLowerInvariant(c));
            }
        }

        return Regex.Replace(builder.ToString().Normalize(NormalizationForm.FormC), @"\s+", " ", RegexOptions.None, Timeout).Trim();
    }
}
