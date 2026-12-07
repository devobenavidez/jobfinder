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
/// Genérico: ninguna fuente tiene código propio aquí. Lo de una fuente que ya no está registrada se
/// retira con <see cref="SourceTerms.UnknownSourceMaxAge"/>. Al retirar, se vacía la explicación del
/// puntaje que salió de una oferta retirada.
/// </summary>
internal sealed class PostingRetirement(JobFinderDbContext db, IEnumerable<IJobSource> sources, TimeProvider clock)
{
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        DateTimeOffset now = clock.GetUtcNow();
        SourceDescriptor[] descriptors = [.. sources.Select(s => s.Descriptor)];
        foreach (SourceDescriptor source in descriptors.Where(d => d.Cache.MaxAge is not null))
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

        string[] known = [.. descriptors.Select(d => d.Id)];
        DateTimeOffset unknownCutoff = now - SourceTerms.UnknownSourceMaxAge(descriptors);
        await db.JobPostings
            .Where(p => !known.Contains(p.SourceId) && p.LastConfirmedAt <= unknownCutoff)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);
        await db.SourceResponses
            .Where(r => !known.Contains(r.SourceId) && r.FetchedAt <= unknownCutoff)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);

        // La explicación del puntaje sale de la mejor oferta del grupo (la primera). Si esa oferta se
        // retiró y no quedó en la foto, su explicación deriva de contenido que ya no puede quedar:
        // se vacía; el número del puntaje se conserva.
        await db.Database.ExecuteSqlRawAsync(
            "UPDATE search_run_results r SET factors = '[]'::jsonb " +
            "WHERE r.factors <> '[]'::jsonb " +
            "AND NOT jsonb_exists(r.snapshot, (r.posting_ids[1])::text) " +
            "AND NOT EXISTS (SELECT 1 FROM job_postings p WHERE p.id = r.posting_ids[1])",
            cancellationToken).ConfigureAwait(false);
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
            // Espera a la búsqueda en curso: no borra entre su carga y su guardado.
            using IDisposable turn = await scope.ServiceProvider.GetRequiredService<SearchRunGate>().EnterAsync(cancellationToken).ConfigureAwait(false);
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
