using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;

namespace JobFinder.Sources.Infrastructure;

/// <summary>Convierte HTML de descripciones a texto plano (SRC-005, ADR-007).</summary>
public static partial class HtmlText
{
    private static readonly HtmlParser Parser = new();

    private static readonly HashSet<string> BlockTags = new(StringComparer.OrdinalIgnoreCase)
    {
        "p", "div", "section", "article", "header", "footer", "ul", "ol", "li", "h1", "h2", "h3",
        "h4", "h5", "h6", "table", "tr", "blockquote", "pre", "dl", "dt", "dd",
    };

    private static readonly HashSet<string> SkippedTags = new(StringComparer.OrdinalIgnoreCase)
    {
        "script", "style", "noscript", "template", "head", "iframe", "object", "svg", "canvas",
    };

    /// <summary>
    /// Devuelve el texto visible: bloques y <c>br</c> como saltos de línea, ítems de lista con
    /// "- ", celdas separadas, entidades decodificadas y espacios colapsados. <c>null</c> o vacío
    /// devuelve "".
    /// <list type="bullet">
    /// <item>Solo se trata como HTML si trae etiquetas HTML reconocibles (una de cierre o una sin
    /// atributos); así un texto plano como <c>a&lt;b and c&gt;d</c> no pierde nada.</item>
    /// <item>Dentro del HTML, un <c>&lt;</c> que no abre una etiqueta (conocida, con prefijo de Word
    /// como <c>o:p</c>, comentario o <c>&lt;?xml</c>) es texto (<c>List&lt;string&gt;</c>).</item>
    /// <item>Una etiqueta que llega escapada es <b>contenido</b>, no marcado (<c>&amp;lt;script&amp;gt;</c>
    /// en "previene XSS"): se convierte una sola vez. Excepción: si la descripción entera llega
    /// escapada, sin ninguna etiqueta real (Greenhouse), se decodifica y se convierte; aun así
    /// <c>script</c>, <c>style</c>, <c>template</c>… quedan como texto.</item>
    /// <item>Entidades que quedan tras convertir (HTML escapado dos veces) se decodifican una vez más.</item>
    /// </list>
    /// </summary>
    public static string ToPlainText(string? html)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return string.Empty;
        }

        if (LooksLikeHtml().IsMatch(html))
        {
            return FromHtml(html, rawTextIsContent: false);
        }

        string decoded = WebUtility.HtmlDecode(html);
        return decoded != html && LooksLikeHtml().IsMatch(decoded)
            ? FromHtml(decoded, rawTextIsContent: true)
            : Normalize(decoded);
    }

    /// <summary>Texto de una línea (título, empresa): sin etiquetas, entidades decodificadas y espacios colapsados.</summary>
    public static string ToInlineText(string? text) =>
        string.Join(' ', ToPlainText(text).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static string FromHtml(string html, bool rawTextIsContent)
    {
        string prepared = StrayLessThan().Replace(html, "&lt;");

        // Un elemento con guion solo es etiqueta si se cierra en algún punto (<custom-el>x</custom-el>);
        // sin cierre es una mención (<ng-template>, <router-outlet>) y se conserva como texto.
        string withCustom = prepared;
        prepared = CustomElement().Replace(withCustom, m =>
            withCustom.Contains("</" + m.Groups[1].Value, StringComparison.OrdinalIgnoreCase) ? m.Value : "&lt;" + m.Value[1..]);

        if (rawTextIsContent)
        {
            prepared = RawTextTag().Replace(prepared, "&lt;");
        }
        else
        {
            // Un <script> que no se cierra antes del siguiente <script> es una mención mal escapada
            // por la fuente: si se tratara como elemento, se comería todo lo que sigue.
            foreach (string name in RawTextElements.Split('|'))
            {
                prepared = EscapeUnclosed(prepared, name);
            }
        }

        using var document = Parser.ParseDocument(prepared);
        var builder = new StringBuilder();
        Walk(document.Body ?? (INode)document, builder);
        string text = Normalize(builder.ToString());
        return LeftoverEntity().IsMatch(text) ? Normalize(WebUtility.HtmlDecode(text)) : text;
    }

    /// <summary>
    /// Escapa cada apertura de <paramref name="name"/> que no tiene su cierre antes de la siguiente
    /// apertura. Vale para elementos de texto crudo, que no se anidan.
    /// </summary>
    private static string EscapeUnclosed(string html, string name)
    {
        MatchCollection opens = Regex.Matches(html, "<" + name + @"\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        if (opens.Count == 0)
        {
            return html;
        }

        var builder = new StringBuilder(html);
        for (int i = opens.Count - 1; i >= 0; i--)
        {
            int start = opens[i].Index;
            int next = i + 1 < opens.Count ? opens[i + 1].Index : html.Length;
            int close = html.IndexOf("</" + name, start, StringComparison.OrdinalIgnoreCase);
            if (close < 0 || close >= next)
            {
                builder.Remove(start, 1).Insert(start, "&lt;");
            }
        }

        return builder.ToString();
    }

    private const string Elements =
        "a|abbr|address|area|article|aside|audio|b|base|bdi|bdo|big|blockquote|body|br|button|canvas|caption|center|cite|code|col|colgroup|dd|del|details|dfn|div|dl|dt|em|embed|fieldset|figcaption|figure|font|footer|form|h[1-6]|head|header|hr|html|i|iframe|img|input|ins|kbd|label|legend|li|link|main|map|mark|meta|nav|noscript|object|ol|optgroup|option|p|picture|pre|q|s|samp|script|section|select|small|source|span|strike|strong|style|sub|summary|sup|svg|table|tbody|td|template|textarea|tfoot|th|thead|time|title|tr|tt|u|ul|var|video|wbr|xmp|nobr|menu|dialog|acronym|math|marquee|blink|basefont|ruby|rt|rp|output|progress|meter|data|slot";

    private const string RawTextElements = "script|style|template|noscript|iframe|textarea|title|xmp";

    /// <summary>Etiqueta de cierre conocida, etiqueta conocida sin atributos, o <c>br</c>/<c>hr</c>/<c>img</c>.</summary>
    [GeneratedRegex(
        "</(?:" + Elements + @")\s*>|<(?:" + Elements + @")\s*/?>|<(?:br|hr|img)\b[^<>]*>",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LooksLikeHtml();

    /// <summary>
    /// Un <c>&lt;</c> que no abre una etiqueta conocida, una con prefijo (<c>o:p</c>), un cierre, un
    /// comentario ni una instrucción (<c>&lt;?xml</c>).
    /// </summary>
    [GeneratedRegex(
        "<(?!/?(?:(?:" + Elements + @")|[a-z][\w.-]*:[a-z][\w.-]*|[a-z][a-z0-9]*-[a-z0-9-]*)[\s/>]|[!?])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex StrayLessThan();

    /// <summary>Apertura de un elemento con guion (<c>custom-el</c>, <c>ng-template</c>).</summary>
    [GeneratedRegex(@"<([a-z][a-z0-9]*-[a-z0-9-]*)(?=[\s/>])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CustomElement();

    /// <summary>Apertura o cierre de un elemento cuyo contenido se descartaría (script, style…).</summary>
    [GeneratedRegex(
        "<(?=/?(?:" + RawTextElements + @")\b)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex RawTextTag();

    [GeneratedRegex(@"&(?:[a-z][a-z0-9]*|#[0-9]+|#x[0-9a-f]+);", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LeftoverEntity();

    private static void Walk(INode node, StringBuilder builder)
    {
        foreach (INode child in node.ChildNodes)
        {
            switch (child)
            {
                case IText text:
                    builder.Append(text.Data);
                    break;
                case IElement element when SkippedTags.Contains(element.LocalName):
                    break;
                case IElement { LocalName: "br" }:
                    builder.Append('\n');
                    break;
                case IElement element when element.LocalName is "td" or "th":
                    builder.Append(' ');
                    Walk(element, builder);
                    builder.Append(' ');
                    break;
                case IElement element:
                    bool block = BlockTags.Contains(element.LocalName);
                    if (block)
                    {
                        builder.Append('\n');
                    }

                    if (element.LocalName == "li")
                    {
                        builder.Append("- ");
                    }

                    Walk(element, builder);
                    if (block)
                    {
                        builder.Append('\n');
                    }

                    break;
            }
        }
    }

    private static string Normalize(string raw)
    {
        var lines = new List<string>();
        foreach (string line in raw.Split('\n'))
        {
            string collapsed = string.Join(' ', line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
            bool previousBlank = lines.Count == 0 || lines[^1].Length == 0;
            if (collapsed.Length > 0 || !previousBlank)
            {
                lines.Add(collapsed);
            }
        }

        return string.Join('\n', lines).Trim();
    }
}
