using System.Runtime.CompilerServices;
using System.Text.Json;
using JobFinder.Sources.Abstractions;

namespace JobFinder.Sources;

/// <summary>
/// Fuente con una API JSON (Himalayas, Get on Board, Jobicy, Remotive…). El adaptador solo arma la
/// petición y traduce la respuesta; <see cref="JobPosting.DescriptionText"/> puede venir en HTML.
/// </summary>
/// <typeparam name="TResponse">Forma de la respuesta de la API.</typeparam>
public abstract class JsonApiSource<TResponse>(SourceDependencies dependencies) : JobSourceBase(dependencies)
{
    /// <summary>Opciones de deserialización (por defecto, convenciones web).</summary>
    protected virtual JsonSerializerOptions SerializerOptions { get; } = new(JsonSerializerDefaults.Web);

    /// <summary>Arma la petición para la consulta.</summary>
    protected abstract HttpRequestMessage BuildRequest(SourceQuery query);

    /// <summary>Traduce la respuesta a ofertas. Lo que la fuente no dice queda vacío (SRC-001).</summary>
    protected abstract IEnumerable<JobPosting> Map(TResponse response);

    private protected override async IAsyncEnumerable<JobPosting> FetchAsync(
        SourceQuery query, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        using HttpRequestMessage request = BuildRequest(query);
        string body = await SendAsync(request, cancellationToken).ConfigureAwait(false);
        foreach (JobPosting posting in Interpret(body))
        {
            yield return posting;
        }
    }

    /// <summary>
    /// Consulta de estado (SRC-016, ADR-011) para fuentes que implementan <see cref="IJobStatusSource"/>:
    /// valida el lote contra <see cref="StatusCheckPolicy.BatchSize"/>, llama con el límite propio de
    /// estado, y devuelve un estado por id pedido (<see cref="PostingStatus.Unknown"/> si la fuente no lo
    /// confirma). Las fallas se traducen como en la búsqueda.
    /// </summary>
    /// <typeparam name="TStatusResponse">Forma de la respuesta de estado.</typeparam>
    private protected async Task<IReadOnlyDictionary<string, PostingStatus>> CheckStatusesAsync<TStatusResponse>(
        IReadOnlyCollection<string> externalIds,
        Func<IReadOnlyList<string>, HttpRequestMessage> buildRequest,
        Func<TStatusResponse, IEnumerable<KeyValuePair<string, PostingStatus>>> map,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(externalIds);
        ArgumentNullException.ThrowIfNull(buildRequest);
        ArgumentNullException.ThrowIfNull(map);
        StatusCheckPolicy policy = Descriptor.StatusCheck
            ?? throw new InvalidOperationException($"{Descriptor.Id} no declara StatusCheck.");
        List<string> ids = [.. externalIds.Where(id => !string.IsNullOrWhiteSpace(id)).Select(id => id.Trim()).Distinct(StringComparer.Ordinal)];
        ArgumentOutOfRangeException.ThrowIfGreaterThan(ids.Count, policy.BatchSize, nameof(externalIds));
        cancellationToken.ThrowIfCancellationRequested();
        if (ids.Count == 0)
        {
            return new Dictionary<string, PostingStatus>(StringComparer.Ordinal);
        }

        return await TranslatingAsync(async () =>
        {
            using HttpRequestMessage request = buildRequest(ids);
            string body = await SendStatusAsync(request, cancellationToken).ConfigureAwait(false);
            TStatusResponse? response;
            try
            {
                response = JsonSerializer.Deserialize<TStatusResponse>(body, SerializerOptions);
            }
            catch (JsonException ex)
            {
                throw new SourceResponseException(Descriptor.Id, "JSON de estado inválido", ex);
            }

            if (response is null)
            {
                throw new SourceResponseException(Descriptor.Id, "respuesta de estado vacía");
            }

            var statuses = ids.ToDictionary(id => id, _ => PostingStatus.Unknown, StringComparer.Ordinal);
            foreach (KeyValuePair<string, PostingStatus> pair in map(response))
            {
                if (statuses.ContainsKey(pair.Key))
                {
                    statuses[pair.Key] = Enum.IsDefined(pair.Value) ? pair.Value : PostingStatus.Unknown;
                }
            }

            return (IReadOnlyDictionary<string, PostingStatus>)statuses;
        }, cancellationToken).ConfigureAwait(false);
    }

    private List<JobPosting> Interpret(string body)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return [];
        }

        TResponse? response;
        try
        {
            response = JsonSerializer.Deserialize<TResponse>(body, SerializerOptions);
        }
        catch (JsonException ex)
        {
            throw new SourceResponseException(Descriptor.Id, "JSON inválido", ex);
        }

        return response is null ? [] : MapSafely(() => Map(response));
    }
}
