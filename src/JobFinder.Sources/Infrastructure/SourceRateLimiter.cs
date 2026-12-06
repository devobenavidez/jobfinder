using System.Collections.Concurrent;
using JobFinder.Sources.Abstractions;

namespace JobFinder.Sources.Infrastructure;

/// <summary>
/// Ventana fija por fuente, en memoria (SRC-010), más el bloqueo que pide la fuente con un
/// <c>429</c>. Se reinicia con el proceso: JF-005 lo persiste.
/// </summary>
public sealed class SourceRateLimiter(TimeProvider timeProvider)
{
    private readonly ConcurrentDictionary<string, Window> _windows = new(StringComparer.Ordinal);

    /// <summary>Consume un permiso si hay cupo; si no, devuelve cuánto falta para que se libere.</summary>
    public bool TryAcquire(string sourceId, RateLimitPolicy policy, out TimeSpan retryAfter)
    {
        ArgumentNullException.ThrowIfNull(policy);
        Window window = _windows.GetOrAdd(sourceId, _ => new Window());
        DateTimeOffset now = timeProvider.GetUtcNow();
        lock (window)
        {
            if (window.BlockedUntil is { } until && now < until)
            {
                retryAfter = until - now;
                return false;
            }

            if (window.Start is null || now - window.Start.Value >= policy.Window)
            {
                window.Start = now;
                window.Used = 0;
            }

            if (window.Used < policy.Permits)
            {
                window.Used++;
                retryAfter = TimeSpan.Zero;
                return true;
            }

            retryAfter = window.Start.Value + policy.Window - now;
            return false;
        }
    }

    /// <summary>Bloquea la fuente hasta <paramref name="until"/> (la fuente respondió 429).</summary>
    public void BlockUntil(string sourceId, DateTimeOffset until)
    {
        Window window = _windows.GetOrAdd(sourceId, _ => new Window());
        lock (window)
        {
            if (window.BlockedUntil is null || until > window.BlockedUntil)
            {
                window.BlockedUntil = until;
            }
        }
    }

    private sealed class Window
    {
        public DateTimeOffset? BlockedUntil { get; set; }

        public DateTimeOffset? Start { get; set; }

        public int Used { get; set; }
    }
}
