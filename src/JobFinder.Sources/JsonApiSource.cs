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
