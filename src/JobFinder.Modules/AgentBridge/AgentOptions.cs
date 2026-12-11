using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace JobFinder.Modules.AgentBridge;

/// <summary>
/// Configuración del puente al agente (JF-007). <see cref="BaseDirectory"/> es relativo al
/// <see cref="IHostEnvironment.ContentRootPath"/> por defecto; todas las demás carpetas se
/// derivan como <c>&lt;base&gt;/inbox</c>, <c>&lt;base&gt;/outbox</c>, <c>&lt;base&gt;/archive</c>,
/// <c>&lt;base&gt;/rejected</c>. Los nombres de plantilla y esquema quedan abiertos para apuntar
/// a <c>match.v2.md</c> el día que ADR-012 obligue a bump.
/// </summary>
public sealed class AgentOptions
{
    public const string SectionName = "Agent";

    /// <summary>Raíz del puente; relativa a la carpeta de la app si no es ruta absoluta.</summary>
    public string BaseDirectory { get; set; } = "agent";

    /// <summary>Nombre del archivo de esquema vigente dentro de <c>&lt;base&gt;/schemas/</c>.</summary>
    public string SchemaFile { get; set; } = "match.v1.schema.json";

    /// <summary>Nombre del archivo de plantilla vigente dentro de <c>&lt;base&gt;/templates/</c>.</summary>
    public string TemplateFile { get; set; } = "match.v1.md";
}

/// <summary>Resuelve <see cref="AgentPaths"/> a partir de <see cref="AgentOptions"/>.</summary>
public static class AgentPathsFactory
{
    public static AgentPaths Resolve(IOptions<AgentOptions> options, IHostEnvironment env)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(env);
        AgentOptions o = options.Value;
        string baseDir = Path.IsPathFullyQualified(o.BaseDirectory)
            ? o.BaseDirectory
            : Path.GetFullPath(Path.Combine(env.ContentRootPath, o.BaseDirectory));
        return new AgentPaths(
            InboxDir: Path.Combine(baseDir, "inbox"),
            OutboxDir: Path.Combine(baseDir, "outbox"),
            SchemaPath: Path.Combine(baseDir, "schemas", o.SchemaFile),
            TemplatePath: Path.Combine(baseDir, "templates", o.TemplateFile));
    }
}
