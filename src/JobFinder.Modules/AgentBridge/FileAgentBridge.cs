using System.Text;

namespace JobFinder.Modules.AgentBridge;

/// <summary>
/// Implementación del puente usando archivos locales (ADR-004): escribe el prompt del análisis
/// en <c>agent/inbox/</c> con rutas absolutas para el <c>.result.json</c> y el <c>.done</c>
/// esperados. La lectura del outbox vive en <see cref="AgentResultProcessor"/>.
/// </summary>
public sealed class FileAgentBridge : IAgentBridge
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    private readonly PromptBuilder _builder;
    private readonly AgentPaths _paths;

    public FileAgentBridge(PromptBuilder builder, AgentPaths paths)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(paths);
        _builder = builder;
        _paths = paths;
    }

    /// <summary>Carpetas usadas por el puente; expuesto para que el watcher y los handlers las usen.</summary>
    public AgentPaths Paths => _paths;

    public async Task<AgentRequestRef> ExportAsync(AgentRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        BuiltPrompt built = _builder.Build(request);
        Directory.CreateDirectory(_paths.InboxDir);
        Directory.CreateDirectory(_paths.OutboxDir);
        await File.WriteAllTextAsync(built.PromptPath, built.PromptText, Utf8NoBom, cancellationToken).ConfigureAwait(false);
        return new AgentRequestRef(
            request.AnalysisId,
            PromptBuilder.CurrentTemplateVersion,
            built.PromptPath,
            built.ResultPath,
            built.DonePath,
            built.BodySha256);
    }
}
