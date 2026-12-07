using System.Collections.Concurrent;
using JobFinder.Sources.Abstractions;

namespace JobFinder.Sources.Infrastructure;

/// <summary>
/// Ventana fija por fuente (SRC-010), más el bloqueo que pide la fuente con un <c>429</c>. Manda en
/// memoria, pero carga el estado guardado antes de la primera llamada y guarda cada cambio antes de
/// dejar salir la llamada (SRC-013, ADR-009): si no puede cargar o guardar, la llamada no sale.
/// </summary>
public sealed class SourceRateLimiter(ISourceRateLimitStore store, TimeProvider timeProvider) : IDisposable
{
    private readonly ConcurrentDictionary<string, Window> _windows = new(StringComparer.Ordinal);
    private readonly SemaphoreSlim _loadGate = new(1, 1);
    private volatile bool _loaded;

    /// <summary>
    /// Consume un permiso si hay cupo y lo guarda; si no hay cupo, devuelve cuánto falta para que se
    /// libere. Si el estado no se puede cargar o guardar, lanza <see cref="SourceResponseException"/>.
    /// </summary>
    public async Task<(bool Acquired, TimeSpan RetryAfter)> TryAcquireAsync(string sourceId, RateLimitPolicy policy, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(policy);
        await EnsureLoadedAsync(sourceId, cancellationToken).ConfigureAwait(false);
        Window window = _windows.GetOrAdd(sourceId, _ => new Window());
        await window.Gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            DateTimeOffset now = timeProvider.GetUtcNow();
            if (window.BlockedUntil is { } until && now < until)
            {
                return (false, until - now);
            }

            if (window.Start is null || now - window.Start.Value >= policy.Window)
            {
                window.Start = now;
                window.Used = 0;
            }

            if (window.Used >= policy.Permits)
            {
                return (false, window.Start.Value + policy.Window - now);
            }

            // Se consume antes de guardar: si guardar falla, el permiso queda gastado en memoria
            // (contar de más nunca supera el límite) y la llamada no sale.
            window.Used++;
            await SaveAsync(sourceId, window, cancellationToken).ConfigureAwait(false);
            return (true, TimeSpan.Zero);
        }
        finally
        {
            window.Gate.Release();
        }
    }

    /// <summary>Bloquea la fuente hasta <paramref name="until"/> (la fuente respondió 429) y lo guarda.</summary>
    public async Task BlockUntilAsync(string sourceId, DateTimeOffset until, CancellationToken cancellationToken)
    {
        await EnsureLoadedAsync(sourceId, cancellationToken).ConfigureAwait(false);
        Window window = _windows.GetOrAdd(sourceId, _ => new Window());
        await window.Gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (window.BlockedUntil is null || until > window.BlockedUntil)
            {
                window.BlockedUntil = until;
                await SaveAsync(sourceId, window, cancellationToken).ConfigureAwait(false);
            }
        }
        finally
        {
            window.Gate.Release();
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _loadGate.Dispose();
        foreach (Window window in _windows.Values)
        {
            window.Gate.Dispose();
        }
    }

    private async Task EnsureLoadedAsync(string sourceId, CancellationToken cancellationToken)
    {
        if (_loaded)
        {
            return;
        }

        await _loadGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_loaded)
            {
                return;
            }

            IReadOnlyList<SourceRateLimitState> states;
            try
            {
                states = await store.LoadAllAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                throw new SourceResponseException(sourceId, "no se pudo leer el estado del límite de llamadas; no se llama sin saber cuánto cupo queda", ex);
            }

            foreach (SourceRateLimitState state in states)
            {
                _windows[state.SourceId] = new Window { Start = state.WindowStart, Used = state.Used, BlockedUntil = state.BlockedUntil };
            }

            _loaded = true;
        }
        finally
        {
            _loadGate.Release();
        }
    }

    private async Task SaveAsync(string sourceId, Window window, CancellationToken cancellationToken)
    {
        try
        {
            await store.SaveAsync(new SourceRateLimitState(sourceId, window.Start, window.Used, window.BlockedUntil), cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new SourceResponseException(sourceId, "no se pudo guardar el estado del límite de llamadas; la llamada no sale", ex);
        }
    }

    private sealed class Window
    {
        public SemaphoreSlim Gate { get; } = new(1, 1);

        public DateTimeOffset? BlockedUntil { get; set; }

        public DateTimeOffset? Start { get; set; }

        public int Used { get; set; }
    }
}
