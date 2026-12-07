using System.Collections.Concurrent;
using JobFinder.Sources.Abstractions;

namespace JobFinder.Sources.Infrastructure;

/// <summary>
/// Almacén del limitador en memoria: el que queda si nadie registra otro (pruebas de fuentes). La API
/// registra el de <c>Persistence</c> (SRC-013).
/// </summary>
public sealed class InMemorySourceRateLimitStore : ISourceRateLimitStore
{
    private readonly ConcurrentDictionary<string, SourceRateLimitState> _states = new(StringComparer.Ordinal);

    /// <inheritdoc />
    public Task<IReadOnlyList<SourceRateLimitState>> LoadAllAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<SourceRateLimitState>>([.. _states.Values]);

    /// <inheritdoc />
    public Task SaveAsync(SourceRateLimitState state, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(state);
        _states[state.SourceId] = state;
        return Task.CompletedTask;
    }
}
