using System.Runtime.CompilerServices;
using JobFinder.Sources.Abstractions;

namespace JobFinder.Modules.Tests.Jobs;

/// <summary>Fuente falsa: responde lo que el test le diga y cuenta las llamadas. Nunca usa la red.</summary>
public class ScriptedSource(string id, CachePolicy cache, bool listingIsComplete = false, StatusCheckPolicy? statusCheck = null) : IJobSource
{
    private Func<SourceQuery, IReadOnlyList<JobPosting>> _respond = _ => [];

    public SourceDescriptor Descriptor { get; } = new(
        id, $"Fuente {id}", SourceCapabilities.Keyword, new RateLimitPolicy(1000, TimeSpan.FromHours(1)), null, null, cache,
        statusCheck, listingIsComplete);

    private int _calls;

    public int Calls => _calls;

    public System.Collections.Concurrent.ConcurrentQueue<SourceQuery> Queries { get; } = new();

    /// <summary>Demora de cada llamada: deja que dos búsquedas se pisen.</summary>
    public TimeSpan Delay { get; set; }

    /// <summary>Si está puesto, la llamada avisa en <see cref="Entered"/> y espera a que se complete.</summary>
    public TaskCompletionSource? Hold { get; set; }

    /// <summary>Se completa cuando una llamada llegó a la fuente (la búsqueda ya tiene el turno).</summary>
    public TaskCompletionSource Entered { get; private set; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public void Returns(params JobPosting[] postings) => _respond = _ => postings;

    public void Limited(TimeSpan retryAfter) => _respond = _ => throw new SourceRateLimitedException(Descriptor.Id, retryAfter);

    public void Fails() => _respond = _ => throw new SourceResponseException(Descriptor.Id, "caída de prueba");

    public virtual void Reset()
    {
        _calls = 0;
        Queries.Clear();
        Delay = TimeSpan.Zero;
        Hold = null;
        Entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _respond = _ => [];
    }

    public async IAsyncEnumerable<JobPosting> SearchAsync(SourceQuery query, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _calls);
        Queries.Enqueue(query);
        IReadOnlyList<JobPosting> postings = _respond(query);
        // Demora real (no del reloj falso): el reloj de la API no avanza solo.
        await Task.Delay(Delay, cancellationToken);
        Entered.TrySetResult();
        if (Hold is { } hold)
        {
            await hold.Task.WaitAsync(cancellationToken);
        }

        await Task.Yield();
        foreach (JobPosting posting in postings)
        {
            yield return posting;
        }
    }
}

/// <summary>Fuente falsa con consulta de estado (SRC-016): responde lo que el test le diga por id.</summary>
public sealed class ScriptedStatusSource(string id, CachePolicy cache, StatusCheckPolicy statusCheck)
    : ScriptedSource(id, cache, statusCheck: statusCheck), IJobStatusSource
{
    private Dictionary<string, PostingStatus> _statuses = [];

    /// <summary>Cada lote pedido, en orden.</summary>
    public List<IReadOnlyCollection<string>> StatusBatches { get; } = [];

    public void Statuses(Dictionary<string, PostingStatus> statuses) => _statuses = statuses;

    public override void Reset()
    {
        base.Reset();
        _statuses = [];
        StatusBatches.Clear();
    }

    public Task<IReadOnlyDictionary<string, PostingStatus>> GetStatusesAsync(IReadOnlyCollection<string> externalIds, CancellationToken cancellationToken)
    {
        externalIds.Count.Should().BeLessThanOrEqualTo(Descriptor.StatusCheck!.BatchSize, "Jobs respeta el tamaño de lote (SRC-016)");
        StatusBatches.Add(externalIds);
        IReadOnlyDictionary<string, PostingStatus> result = externalIds.ToDictionary(id => id, id => _statuses.GetValueOrDefault(id, PostingStatus.Unknown));
        return Task.FromResult(result);
    }
}
