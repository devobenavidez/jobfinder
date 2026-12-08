using JobFinder.Persistence;
using JobFinder.Persistence.Jobs;
using JobFinder.Sources.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace JobFinder.Modules.Jobs;

/// <summary>
/// Pasada de estado (JOB-016, SRC-016, ADR-011): para cada fuente con <see cref="IJobStatusSource"/>,
/// pregunta por sus ofertas abiertas vistas en los últimos 30 días o con postulación, en lotes de
/// <see cref="StatusCheckPolicy.BatchSize"/>. Una pasada por hora como máximo (se guarda la última) y,
/// si los términos lo piden, nunca en el minuto 00. <see cref="PostingStatus.Closed"/> cierra,
/// <see cref="PostingStatus.Open"/> reabre lo que esta misma consulta había cerrado y
/// <see cref="PostingStatus.Unknown"/> no cambia nada. Genérico: ninguna fuente tiene código aquí.
/// </summary>
public sealed partial class PostingStatusCheck(
    JobFinderDbContext db, IEnumerable<IJobSource> sources, TimeProvider clock, ILogger<PostingStatusCheck> logger)
{
    private static readonly TimeSpan MinInterval = TimeSpan.FromHours(1);
    private static readonly TimeSpan Recent = TimeSpan.FromDays(30);

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        foreach (IJobStatusSource source in sources.OfType<IJobStatusSource>().Where(s => s.Descriptor.StatusCheck is not null))
        {
            await RunSourceAsync(source, source.Descriptor.StatusCheck!, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task RunSourceAsync(IJobStatusSource source, StatusCheckPolicy policy, CancellationToken cancellationToken)
    {
        DateTimeOffset now = clock.GetUtcNow();
        string id = source.Descriptor.Id;
        if (policy.AvoidMinuteZero && now.Minute == 0)
        {
            return;
        }

        SourceStatusPass? pass = await db.SourceStatusPasses.SingleOrDefaultAsync(p => p.SourceId == id, cancellationToken).ConfigureAwait(false);
        if (pass is not null && now - pass.LastStartedAt < MinInterval)
        {
            return;
        }

        if (pass is null)
        {
            pass = new SourceStatusPass { SourceId = id };
            db.SourceStatusPasses.Add(pass);
        }

        // Se guarda antes de llamar: una pasada que falla a medias también cuenta para el límite.
        pass.LastStartedAt = now;
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        DateTimeOffset since = now - Recent;
        List<StoredPosting> postings = await db.JobPostings
            .Where(p => p.SourceId == id
                && (p.ClosedAt == null || p.ClosedBy == ClosureReason.Source)
                && (p.LastConfirmedAt >= since || db.Applications.Any(a => a.GroupId == p.GroupId)))
            .OrderBy(p => p.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (StoredPosting[] batch in postings.Chunk(policy.BatchSize))
        {
            IReadOnlyDictionary<string, PostingStatus> statuses;
            try
            {
                statuses = await source.GetStatusesAsync([.. batch.Select(p => p.ExternalId)], cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is SourceResponseException or SourceRateLimitedException)
            {
                LogPassStopped(logger, id, ex);
                break;
            }

            foreach (StoredPosting posting in batch)
            {
                switch (statuses.GetValueOrDefault(posting.ExternalId, PostingStatus.Unknown))
                {
                    case PostingStatus.Closed when posting.ClosedAt is null:
                        posting.ClosedAt = now;
                        posting.ClosedBy = ClosureReason.Source;
                        break;
                    case PostingStatus.Open when posting.ClosedBy == ClosureReason.Source:
                        posting.ClosedAt = null;
                        posting.ClosedBy = null;
                        break;
                }
            }

            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "La consulta de estado de {SourceId} se cortó; sigue en la próxima pasada.")]
    private static partial void LogPassStopped(ILogger logger, string sourceId, Exception exception);
}

/// <summary>
/// Revisa cada 5 minutos si toca la pasada de estado (<see cref="PostingStatusCheck"/> decide: una por
/// hora, fuera del minuto 00). Espera a la búsqueda en curso, como el retiro.
/// </summary>
public sealed partial class PostingStatusCheckService(IServiceScopeFactory scopes, TimeProvider clock, ILogger<PostingStatusCheckService> logger) : BackgroundService
{
    private static readonly TimeSpan Period = TimeSpan.FromMinutes(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Period, clock);
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
        {
            try
            {
                using IServiceScope scope = scopes.CreateScope();
                using IDisposable turn = await scope.ServiceProvider.GetRequiredService<SearchRunGate>().EnterAsync(stoppingToken).ConfigureAwait(false);
                await scope.ServiceProvider.GetRequiredService<PostingStatusCheck>().RunAsync(stoppingToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogFailed(logger, ex);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Falló la consulta de estado de las fuentes (JOB-016); se reintenta en la próxima revisión.")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
