using System.Collections.Concurrent;
using JobFinder.Sources.Abstractions;

namespace JobFinder.Sources.ContractTests.Fakes;

/// <summary>Almacén del limitador que sobrevive a los hosts del test y puede fallar a pedido.</summary>
public sealed class FakeRateLimitStore : ISourceRateLimitStore
{
    private readonly ConcurrentDictionary<string, SourceRateLimitState> _states = new(StringComparer.Ordinal);

    /// <summary>Cuántas cargas más fallan antes de responder.</summary>
    public int LoadFailures { get; set; }

    public bool FailSave { get; set; }

    public int Saves { get; private set; }

    public Task<IReadOnlyList<SourceRateLimitState>> LoadAllAsync(CancellationToken cancellationToken)
    {
        if (LoadFailures > 0)
        {
            LoadFailures--;
            throw new InvalidOperationException("base no disponible");
        }

        return Task.FromResult<IReadOnlyList<SourceRateLimitState>>([.. _states.Values]);
    }

    public Task SaveAsync(SourceRateLimitState state, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (FailSave)
        {
            throw new InvalidOperationException("base no disponible");
        }

        Saves++;
        _states[state.SourceId] = state;
        return Task.CompletedTask;
    }
}
