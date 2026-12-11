using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using JobFinder.Modules.Profiles.Definition;
using JobFinder.Sources.Abstractions;

namespace JobFinder.Modules.AgentBridge;

/// <summary>
/// Rutas absolutas que usa el puente al agente. Las carpetas de archivado se derivan del padre
/// común de <see cref="InboxDir"/>, así solo hay que configurar la base.
/// </summary>
/// <param name="InboxDir">Carpeta del inbox (<c>agent/inbox</c> en prod).</param>
/// <param name="OutboxDir">Carpeta del outbox (<c>agent/outbox</c> en prod).</param>
/// <param name="SchemaPath">Ruta absoluta del esquema vigente (<c>agent/schemas/match.v1.schema.json</c>).</param>
/// <param name="TemplatePath">Ruta absoluta de la plantilla vigente (<c>agent/templates/match.v1.md</c>).</param>
public sealed record AgentPaths(string InboxDir, string OutboxDir, string SchemaPath, string TemplatePath)
{
    /// <summary>Procesados con éxito: <c>agent/archive/&lt;yyyy-MM&gt;/</c> (AGT-008).</summary>
    public string ArchiveDir => Path.Combine(Parent, "archive");

    /// <summary>Resultados que no pasaron el esquema: <c>agent/rejected/&lt;yyyy-MM&gt;/</c> (AGT-003).</summary>
    public string RejectedDir => Path.Combine(Parent, "rejected");

    /// <summary>Cancelados por el usuario: <c>agent/archive/deleted/&lt;yyyy-MM&gt;/</c> (AGT-009).</summary>
    public string DeletedDir => Path.Combine(ArchiveDir, "deleted");

    private string Parent =>
        Path.GetDirectoryName(InboxDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
        ?? throw new InvalidOperationException("InboxDir debe tener un directorio padre.");
}

/// <summary>
/// Prompt construido: texto completo del archivo (cabecera + separador + cuerpo), cuerpo aislado
/// (lo que se hashea) y su SHA-256. Las rutas se calculan a partir de <see cref="AgentPaths"/> y
/// el id del análisis.
/// </summary>
public sealed record BuiltPrompt(
    string PromptText,
    string Body,
    string BodySha256,
    string PromptPath,
    string ResultPath,
    string DonePath);

/// <summary>
/// Genera el prompt determinista del análisis de encaje (AGT-001, AGT-010).
///
/// Cabecera (no hasheada): carga <c>match.v1.md</c> y sustituye los placeholders
/// <c>{{schemaPath}}</c>, <c>{{resultPath}}</c> y <c>{{donePath}}</c> con rutas absolutas.
///
/// Cuerpo (hasheado): se construye en orden estable — perfil con campos en orden declarado y
/// listas ordenadas con <see cref="StringComparer.Ordinal"/>; oferta con sus fuentes ordenadas
/// por <see cref="JobPosting.SourceId"/>; esquema de salida resumido. Sin fechas del reloj ni
/// GUIDs aleatorios en el cuerpo.
/// </summary>
public sealed class PromptBuilder
{
    /// <summary>Versión vigente de la plantilla, mantenida en sync con <see cref="MatchSchemaExporter.CurrentTemplateVersion"/>.</summary>
    public const string CurrentTemplateVersion = MatchSchemaExporter.CurrentTemplateVersion;

    private readonly AgentPaths _paths;
    private readonly string _headerTemplate;

    public PromptBuilder(AgentPaths paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        _paths = paths;
        _headerTemplate = File.ReadAllText(paths.TemplatePath).ReplaceLineEndings("\n");
    }

    public BuiltPrompt Build(AgentRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        string id = request.AnalysisId.ToString("D", CultureInfo.InvariantCulture);
        string promptPath = Path.Combine(_paths.InboxDir, id + ".prompt.md");
        string resultPath = Path.Combine(_paths.OutboxDir, id + ".result.json");
        string donePath = Path.Combine(_paths.OutboxDir, id + ".done");

        string header = _headerTemplate
            .Replace("{{schemaPath}}", _paths.SchemaPath, StringComparison.Ordinal)
            .Replace("{{resultPath}}", resultPath, StringComparison.Ordinal)
            .Replace("{{donePath}}", donePath, StringComparison.Ordinal);

        string body = BuildBody(request);
        string full = header + body;
        string hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(body)));
        return new BuiltPrompt(full, body, hash, promptPath, resultPath, donePath);
    }

    private static string BuildBody(AgentRequest request)
    {
        var sb = new StringBuilder();
        AppendProfile(sb, request.Profile, request.ProfileVersion);
        AppendOffer(sb, request.GroupId, request.Sources);
        AppendSchemaSummary(sb);
        return sb.ToString();
    }

    private static void AppendProfile(StringBuilder sb, ProfileDefinition profile, int version)
    {
        sb.Append("\n## Perfil (versión ").Append(version.ToString(CultureInfo.InvariantCulture)).Append(")\n\n");
        sb.Append("- **Nombre:** ").Append(profile.Name).Append('\n');
        sb.Append("- **Etiqueta de CV:** ").Append(profile.CvLabel ?? "(ninguna)").Append('\n');
        sb.Append("- **Palabras clave:** ").Append(JoinOrEmpty(Sorted(profile.Keywords))).Append('\n');
        sb.Append("- **Términos de título:** ").Append(JoinOrEmpty(Sorted(profile.TitleTerms))).Append('\n');
        sb.Append("- **Términos excluidos:** ").Append(JoinOrEmpty(Sorted(profile.ExcludedTerms))).Append('\n');
        sb.Append("- **Idiomas aceptados:** ").Append(JoinOrEmpty(Sorted(profile.Languages))).Append('\n');
        sb.Append("- **Antigüedad máxima de publicación:** ")
            .Append(profile.PublishedWithinDays is { } days ? days.ToString(CultureInfo.InvariantCulture) + " días" : "(sin límite)")
            .Append('\n');
        sb.Append("- **País de residencia:** ").Append(profile.ResidenceCountry).Append('\n');
        sb.Append("- **Regiones aceptadas:** ").Append(JoinOrEmpty(Sorted(profile.AcceptedRegions))).Append('\n');
        sb.Append("- **Modalidades:** ").Append(JoinOrEmpty(Sorted(profile.WorkModes.Select(w => w.ToString())))).Append('\n');
        sb.Append("- **Seniorities:** ").Append(JoinOrEmpty(Sorted(profile.Seniorities.Select(s => s.ToString())))).Append('\n');
        sb.Append("- **Salario mínimo:** ").Append(FormatMinSalary(profile.MinSalary)).Append('\n');
        sb.Append("- **Fuentes elegidas:** ").Append(JoinOrEmpty(Sorted(profile.Sources))).Append('\n');
        sb.Append("- **Días para \"sin respuesta\":** ").Append(profile.StaleAfterDays.ToString(CultureInfo.InvariantCulture)).Append('\n');
    }

    private static void AppendOffer(StringBuilder sb, Guid groupId, IReadOnlyList<JobPosting> sources)
    {
        sb.Append("\n## Oferta (grupo ").Append(groupId.ToString("D", CultureInfo.InvariantCulture)).Append(")\n\n");
        sb.Append("Esta oferta aparece en ").Append(sources.Count.ToString(CultureInfo.InvariantCulture))
            .Append(" fuente(s). A continuación cada una, ordenada por `SourceId`.\n");

        foreach (JobPosting posting in sources.OrderBy(p => p.SourceId, StringComparer.Ordinal))
        {
            AppendPosting(sb, posting);
        }
    }

    private static void AppendPosting(StringBuilder sb, JobPosting posting)
    {
        sb.Append("\n### Fuente: ").Append(posting.SourceId).Append("\n\n");
        sb.Append("- **Título:** ").Append(posting.Title).Append('\n');
        sb.Append("- **Empresa:** ").Append(posting.Company).Append('\n');
        sb.Append("- **Modalidad:** ").Append(posting.Mode.ToString()).Append('\n');
        sb.Append("- **Seniority:** ").Append(posting.Seniority?.ToString() ?? "(no especificada)").Append('\n');
        sb.Append("- **Países permitidos:** ").Append(JoinOrEmpty(Sorted(posting.AllowedCountries))).Append('\n');
        sb.Append("- **Regiones permitidas:** ").Append(JoinOrEmpty(Sorted(posting.AllowedRegions))).Append('\n');
        sb.Append("- **Salario:** ").Append(FormatSalary(posting.Salary)).Append('\n');
        sb.Append("- **Publicado:** ")
            .Append(posting.PublishedAt?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "(sin fecha)")
            .Append('\n');
        sb.Append("- **Enlace para aplicar:** ").Append(posting.ApplyUrl).Append('\n');
        sb.Append("- **Enlace de detalle:** ").Append(posting.DetailUrl?.ToString() ?? "(no provisto)").Append('\n');
        sb.Append("- **Descripción:**\n\n");
        sb.Append(posting.DescriptionText.ReplaceLineEndings("\n").TrimEnd()).Append('\n');
    }

    private static void AppendSchemaSummary(StringBuilder sb)
    {
        sb.Append(
            """

            ## Esquema de salida

            Devuelve un JSON que valide contra `match.v1.schema.json` (ruta absoluta en la cabecera).
            Campos y restricciones:

            - `templateVersion` (obligatorio): el string exacto `"match.v1"`.
            - `verdict` (obligatorio): uno de `"Strong"`, `"Partial"`, `"Weak"`.
            - `strengths` (obligatorio): array de hasta 10 strings (1–500 caracteres cada uno).
            - `gaps` (obligatorio): array de hasta 10 strings (1–500 caracteres cada uno).
            - `signals` (obligatorio): array de hasta 10 objetos `{ "type", "message" }`. Puede ir vacío.
              - `type`: kebab-case en minúsculas, 1–50 caracteres (p. ej. `green-flag`, `red-flag`).
              - `message`: 1–500 caracteres.

            El objeto raíz no admite campos extra.

            """);
    }

    private static IEnumerable<string> Sorted(IEnumerable<string> values) =>
        values.OrderBy(v => v, StringComparer.Ordinal);

    private static string JoinOrEmpty(IEnumerable<string> values)
    {
        string joined = string.Join(", ", values);
        return joined.Length == 0 ? "(ninguno)" : joined;
    }

    private static string FormatMinSalary(MinSalary? salary)
    {
        if (salary is null)
        {
            return "(sin mínimo)";
        }

        return string.Create(
            CultureInfo.InvariantCulture,
            $"{salary.Amount} {salary.Currency}/{salary.Period}");
    }

    private static string FormatSalary(SalaryRange? salary)
    {
        if (salary is null)
        {
            return "(no informado)";
        }

        string min = salary.Min?.ToString(CultureInfo.InvariantCulture) ?? "?";
        string max = salary.Max?.ToString(CultureInfo.InvariantCulture) ?? "?";
        string currency = salary.Currency ?? "?";
        return string.Create(CultureInfo.InvariantCulture, $"{min}–{max} {currency}/{salary.Period}");
    }
}
