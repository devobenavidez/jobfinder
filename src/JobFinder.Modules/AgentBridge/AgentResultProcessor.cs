using System.Globalization;
using JobFinder.Persistence;
using JobFinder.Persistence.AgentBridge;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace JobFinder.Modules.AgentBridge;

/// <summary>
/// Procesa los <c>.done</c> del outbox: valida el <c>.result.json</c> hermano, actualiza la fila
/// y mueve los archivos a <c>archive/</c> o <c>rejected/</c> (AGT-003, AGT-007, AGT-008). Lo usan
/// tanto el <see cref="AgentResultWatcher"/> (streaming y barrido periódico) como los tests
/// (invocación directa, determinista).
/// </summary>
public sealed partial class AgentResultProcessor
{
    private readonly IServiceScopeFactory _scopes;
    private readonly AgentPaths _paths;
    private readonly ResultValidator _validator;
    private readonly TimeProvider _clock;
    private readonly ILogger<AgentResultProcessor> _logger;

    public AgentResultProcessor(
        IServiceScopeFactory scopes,
        AgentPaths paths,
        ResultValidator validator,
        TimeProvider clock,
        ILogger<AgentResultProcessor> logger)
    {
        ArgumentNullException.ThrowIfNull(scopes);
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(validator);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(logger);
        _scopes = scopes;
        _paths = paths;
        _validator = validator;
        _clock = clock;
        _logger = logger;
    }

    /// <summary>Procesa todos los <c>.done</c> presentes en el outbox (AGT-007 barrido).</summary>
    public async Task SweepAsync(CancellationToken cancellationToken)
    {
        if (!Directory.Exists(_paths.OutboxDir))
        {
            return;
        }

        foreach (string donePath in Directory.EnumerateFiles(_paths.OutboxDir, "*.done"))
        {
            cancellationToken.ThrowIfCancellationRequested();
            await ProcessDoneAsync(donePath, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Procesa un <c>.done</c> puntual. Idempotente: si la fila ya no está <c>Pending</c> o no
    /// existe, los archivos se consideran huérfanos y se mueven a <c>archive/deleted/</c>.
    /// </summary>
    public async Task ProcessDoneAsync(string donePath, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(donePath);
        string idPart = Path.GetFileNameWithoutExtension(donePath);
        if (!Guid.TryParse(idPart, out Guid analysisId))
        {
            return;
        }

        string resultPath = Path.Combine(_paths.OutboxDir, idPart + ".result.json");
        if (!File.Exists(resultPath))
        {
            // AGT-007: solo procesamos resultados con su .done. Si el .done llegó antes que el
            // .result.json (improbable), el barrido periódico lo recogerá cuando el .result exista.
            return;
        }

        try
        {
            using IServiceScope scope = _scopes.CreateScope();
            JobFinderDbContext db = scope.ServiceProvider.GetRequiredService<JobFinderDbContext>();

            AgentAnalysis? row = await db.AgentAnalyses.SingleOrDefaultAsync(a => a.Id == analysisId, cancellationToken).ConfigureAwait(false);
            if (row is null)
            {
                LogOrphanResult(_logger, analysisId);
                AgentFileMoves.ToDeleted(analysisId, _paths, _clock);
                return;
            }

            if (row.Status != AgentAnalysisStatus.Pending)
            {
                // AGT-009 racing con un cancel/paste manual: la fila ya está en estado final.
                LogRacingResult(_logger, analysisId, row.Status);
                AgentFileMoves.ToDeleted(analysisId, _paths, _clock);
                return;
            }

            string resultJson = await File.ReadAllTextAsync(resultPath, cancellationToken).ConfigureAwait(false);
            ResultValidation validation = _validator.Validate(resultJson);
            DateTimeOffset now = _clock.GetUtcNow();

            if (validation.IsValid)
            {
                row.Status = AgentAnalysisStatus.Completed;
                row.ResultJson = validation.NormalizedJson;
                row.CompletedAt = now;
                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                AgentFileMoves.ToArchive(analysisId, _paths, _clock);
                LogCompleted(_logger, analysisId);
            }
            else
            {
                row.Status = AgentAnalysisStatus.Rejected;
                row.RejectedReason = validation.Reason;
                row.CompletedAt = now;
                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                AgentFileMoves.ToRejected(analysisId, _paths, _clock, validation.Reason ?? string.Empty);
                LogRejected(_logger, analysisId, validation.Reason ?? "(sin detalle)");
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Dejamos los archivos en el outbox; el próximo barrido (o un reinicio) reintentará.
            LogProcessingFailed(_logger, ex, donePath);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Resultado huérfano en el outbox (id {AnalysisId} sin fila); se movió a archive/deleted.")]
    private static partial void LogOrphanResult(ILogger logger, Guid analysisId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Resultado para análisis {AnalysisId} llegó con estado {Status}; se movió a archive/deleted.")]
    private static partial void LogRacingResult(ILogger logger, Guid analysisId, AgentAnalysisStatus status);

    [LoggerMessage(Level = LogLevel.Information, Message = "Análisis {AnalysisId} completado por el watcher.")]
    private static partial void LogCompleted(ILogger logger, Guid analysisId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Análisis {AnalysisId} rechazado por el watcher: {Reason}.")]
    private static partial void LogRejected(ILogger logger, Guid analysisId, string reason);

    [LoggerMessage(Level = LogLevel.Error, Message = "Falló el procesamiento de {DonePath}.")]
    private static partial void LogProcessingFailed(ILogger logger, Exception exception, string donePath);
}
