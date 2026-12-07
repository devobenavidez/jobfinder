using System.Runtime.CompilerServices;
using JobFinder.Sources.Abstractions;

namespace JobFinder.Modules.Tests.Jobs;

/// <summary>Fuente falsa: responde lo que el test le diga y cuenta las llamadas. Nunca usa la red.</summary>
public sealed class ScriptedSource(string id, CachePolicy cache) : IJobSource
{
    private Func<SourceQuery, IReadOnlyList<JobPosting>> _respond = _ => [];

    public SourceDescriptor Descriptor { get; } = new(
        id, $"Fuente {id}", SourceCapabilities.Keyword, new RateLimitPolicy(1000, TimeSpan.FromHours(1)), null, null, cache);

    public int Calls { get; private set; }

    public List<SourceQuery> Queries { get; } = [];

    public void Returns(params JobPosting[] postings) => _respond = _ => postings;

    public void Limited(TimeSpan retryAfter) => _respond = _ => throw new SourceRateLimitedException(Descriptor.Id, retryAfter);

    public void Fails() => _respond = _ => throw new SourceResponseException(Descriptor.Id, "caída de prueba");

    public void Reset()
    {
        Calls = 0;
        Queries.Clear();
        _respond = _ => [];
    }

    public async IAsyncEnumerable<JobPosting> SearchAsync(SourceQuery query, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        Calls++;
        Queries.Add(query);
        IReadOnlyList<JobPosting> postings = _respond(query);
        await Task.Yield();
        foreach (JobPosting posting in postings)
        {
            yield return posting;
        }
    }
}
