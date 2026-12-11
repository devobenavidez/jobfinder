using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace JobFinder.Modules.AgentBridge;

/// <summary>
/// Vigila el outbox (AGT-007): barrido al arrancar, <see cref="FileSystemWatcher"/> para
/// <c>*.done</c> en vivo y barrido periódico cada <see cref="SweepInterval"/> como red de
/// seguridad por si el <see cref="FileSystemWatcher"/> pierde eventos.
/// </summary>
public sealed partial class AgentResultWatcher : BackgroundService
{
    /// <summary>Intervalo del barrido de seguridad periódico.</summary>
    public static readonly TimeSpan SweepInterval = TimeSpan.FromMinutes(1);

    private readonly AgentResultProcessor _processor;
    private readonly AgentPaths _paths;
    private readonly TimeProvider _clock;
    private readonly ILogger<AgentResultWatcher> _logger;

    public AgentResultWatcher(
        AgentResultProcessor processor,
        AgentPaths paths,
        TimeProvider clock,
        ILogger<AgentResultWatcher> logger)
    {
        ArgumentNullException.ThrowIfNull(processor);
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(logger);
        _processor = processor;
        _paths = paths;
        _clock = clock;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        Directory.CreateDirectory(_paths.OutboxDir);

        // Barrido al arrancar: procesa lo que quedó mientras Selrole estaba apagado.
        await _processor.SweepAsync(stoppingToken).ConfigureAwait(false);

        using FileSystemWatcher fsw = new(_paths.OutboxDir, "*.done")
        {
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.CreationTime | NotifyFilters.LastWrite,
            IncludeSubdirectories = false,
            EnableRaisingEvents = true,
        };
        fsw.Created += OnDoneEvent;
        fsw.Renamed += OnDoneEvent;

        using PeriodicTimer sweepTimer = new(SweepInterval, _clock);
        try
        {
            while (await sweepTimer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
            {
                await _processor.SweepAsync(stoppingToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // Shutdown.
        }
        finally
        {
            fsw.Created -= OnDoneEvent;
            fsw.Renamed -= OnDoneEvent;
        }
    }

    private void OnDoneEvent(object sender, FileSystemEventArgs args)
    {
        // Disparo fire-and-forget: ProcessDoneAsync es idempotente y atrapa sus propias
        // excepciones; no queremos bloquear el hilo del watcher.
        _ = Task.Run(async () =>
        {
            try
            {
                await _processor.ProcessDoneAsync(args.FullPath, CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                LogWatcherFailure(_logger, ex, args.FullPath);
            }
        });
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Falló el disparo del watcher para {Path}.")]
    private static partial void LogWatcherFailure(ILogger logger, Exception exception, string path);
}
