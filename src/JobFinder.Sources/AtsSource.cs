using System.Runtime.CompilerServices;
using System.Text.Json;
using JobFinder.Sources.Abstractions;

namespace JobFinder.Sources;

/// <summary>Configuración de una fuente ATS: los tableros de empresa a recorrer.</summary>
public interface IHasCompanyBoards
{
    /// <summary>Identificadores de tablero (por ejemplo, el slug de la empresa en Greenhouse).</summary>
    IReadOnlyList<string> Boards { get; }
}

/// <summary>
/// Fuente ATS (Greenhouse, Lever, Ashby): recorre los tableros de <see cref="SourceQuery.Settings"/>
/// con una petición por tablero. Sin settings o sin tableros, no hay ofertas.
/// </summary>
/// <typeparam name="TSettings">Configuración por perfil.</typeparam>
/// <typeparam name="TResponse">Forma de la respuesta de un tablero.</typeparam>
public abstract class AtsSource<TSettings, TResponse>(SourceDependencies dependencies) : JobSourceBase(dependencies)
    where TSettings : IHasCompanyBoards
{
    /// <summary>Opciones de deserialización (por defecto, convenciones web).</summary>
    protected virtual JsonSerializerOptions SerializerOptions { get; } = new(JsonSerializerDefaults.Web);

    /// <summary>Arma la petición de un tablero.</summary>
    protected abstract HttpRequestMessage BuildRequest(string board, SourceQuery query);

    /// <summary>Traduce la respuesta de un tablero a ofertas.</summary>
    protected abstract IEnumerable<JobPosting> Map(TResponse response, string board);

    private protected override async IAsyncEnumerable<JobPosting> FetchAsync(
        SourceQuery query, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        foreach (string board in BoardsOf(query))
        {
            cancellationToken.ThrowIfCancellationRequested();
            using HttpRequestMessage request = BuildRequest(board, query);
            string body = await SendAsync(request, cancellationToken).ConfigureAwait(false);
            foreach (JobPosting posting in Interpret(body, board))
            {
                yield return posting;
            }
        }
    }

    /// <summary>Tableros sin vacíos ni repetidos: cada uno cuesta una llamada (SRC-010).</summary>
    private List<string> BoardsOf(SourceQuery query)
    {
        if (query.Settings is not { } element)
        {
            return [];
        }

        TSettings? settings;
        try
        {
            settings = element.Deserialize<TSettings>(SerializerOptions);
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or InvalidOperationException)
        {
            throw new SourceResponseException(Descriptor.Id, "configuración de tableros inválida", ex);
        }

        return [.. (settings?.Boards ?? [])
            .Where(b => !string.IsNullOrWhiteSpace(b))
            .Select(b => b.Trim())
            .Distinct(StringComparer.Ordinal)];
    }

    private List<JobPosting> Interpret(string body, string board)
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
            throw new SourceResponseException(Descriptor.Id, $"JSON inválido en el tablero '{board}'", ex);
        }

        return response is null ? [] : MapSafely(() => Map(response, board));
    }
}
