using JobFinder.Persistence;
using JobFinder.Sources.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace JobFinder.Modules.Jobs;

/// <summary>
/// Retiro por términos (JOB-011, ADR-009): de toda fuente con <c>MaxAge</c> (Get on Board, 24 h) se
/// quitan las ofertas guardadas sin confirmar en ese plazo y las respuestas guardadas más viejas.
/// Genérico: ninguna fuente tiene código propio aquí.
/// </summary>
internal sealed class PostingRetirement(JobFinderDbContext db, IEnumerable<IJobSource> sources, TimeProvider clock)
{
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        DateTimeOffset now = clock.GetUtcNow();
        foreach (SourceDescriptor source in sources.Select(s => s.Descriptor).Where(d => d.Cache.MaxAge is not null))
        {
            DateTimeOffset cutoff = now - source.Cache.MaxAge!.Value;
            await db.JobPostings
                .Where(p => p.SourceId == source.Id && p.LastConfirmedAt <= cutoff)
                .ExecuteDeleteAsync(cancellationToken)
                .ConfigureAwait(false);
            await db.SourceResponses
                .Where(r => r.SourceId == source.Id && r.FetchedAt <= cutoff)
                .ExecuteDeleteAsync(cancellationToken)
                .ConfigureAwait(false);
        }
    }
}

/// <summary>Corre el retiro al arrancar y cada hora (JOB-011): sin él se incumplen los términos de Get on Board.</summary>
public sealed partial class PostingRetirementService(IServiceScopeFactory scopes, TimeProvider clock, ILogger<PostingRetirementService> logger) : BackgroundService
{
    private static readonly TimeSpan Period = TimeSpan.FromHours(1);

    /// <summary>El primer retiro termina antes de seguir arrancando.</summary>
    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        await RetireAsync(cancellationToken).ConfigureAwait(false);
        await base.StartAsync(cancellationToken).ConfigureAwait(false);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Period, clock);
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
        {
            await RetireAsync(stoppingToken).ConfigureAwait(false);
        }
    }

    private async Task RetireAsync(CancellationToken cancellationToken)
    {
        try
        {
            using IServiceScope scope = scopes.CreateScope();
            await scope.ServiceProvider.GetRequiredService<PostingRetirement>().RunAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogRetirementFailed(logger, ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "No se pudo retirar lo vencido por términos de las fuentes (JOB-011); se reintenta en la próxima pasada.")]
    private static partial void LogRetirementFailed(ILogger logger, Exception exception);
}
