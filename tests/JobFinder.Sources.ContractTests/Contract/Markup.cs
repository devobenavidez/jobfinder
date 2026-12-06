using System.Net;
using System.Text.RegularExpressions;

namespace JobFinder.Sources.ContractTests.Contract;

/// <summary>
/// Qué cuenta como marcado sin convertir (SRC-005): una etiqueta conocida abierta y cerrada, un
/// <c>br</c>, una etiqueta de Word, <c>&lt;?xml</c>, o una etiqueta conocida que quedó escapada
/// (<c>&amp;lt;p&amp;gt;</c>). Una mención suelta como <c>&lt;div&gt;</c> o <c>&lt;script&gt;</c> es
/// contenido y no cuenta.
/// </summary>
public static partial class Markup
{
    private const string Tags = "p|div|span|li|ul|ol|b|strong|i|em|a|h[1-6]|table|tr|td|th|blockquote|pre|code";

    /// <summary>
    /// <c>true</c> si <paramref name="text"/> trae marcado sin convertir. Con <paramref name="raw"/>
    /// (la descripción tal como la entregó la fuente) se excusa el marcado que la fuente mandó como
    /// contenido: escapado dentro de HTML real, o escapado dos veces. Es lo que la conversión debe
    /// dejar como texto (enmienda *Tercera verificación*).
    /// </summary>
    public static bool Remains(string text, string? raw = null) =>
        LeftoverMarkup().Matches(text).Any(m => !IsEscapedContent(m.Value, raw));

    private static bool IsEscapedContent(string markup, string? raw)
    {
        if (string.IsNullOrEmpty(raw))
        {
            return false;
        }

        // La conversión colapsa espacios: se compara con los espacios colapsados en ambos lados.
        string source = Spaces().Replace(raw, " ");
        string once = WebUtility.HtmlEncode(Spaces().Replace(markup, " "));
        return (RealTag().IsMatch(raw) && source.Contains(once, StringComparison.Ordinal))
            || source.Contains(WebUtility.HtmlEncode(once), StringComparison.Ordinal);
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(
        "<(" + Tags + @")\b[^<>]*>[\s\S]*?</\1\s*>|<br\s*/?>|</?[a-z]+:[a-z]+\b[^<>]*>|<\?xml|&(?:lt|#0*60|#x0*3c);/?(?:" + Tags + @")\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LeftoverMarkup();

    [GeneratedRegex(@"</?[a-z][a-z0-9]*(?:\s[^<>]*)?/?>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex RealTag();
}
