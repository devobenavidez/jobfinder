using System.Runtime.CompilerServices;
using JobFinder.Sources.Abstractions;
using JobFinder.Sources.Infrastructure;
using Microsoft.Extensions.Logging;
using Polly.CircuitBreaker;
using Polly.Timeout;

namespace JobFinder.Sources;

/// <summary>Dependencias comunes de toda fuente; se inyectan como un solo parámetro.</summary>
public sealed class SourceDependencies(IHttpClientFactory httpClientFactory, ILoggerFactory loggerFactory, TimeProvider timeProvider)
{
    internal IHttpClientFactory HttpClientFactory { get; } = httpClientFactory;

    internal ILoggerFactory LoggerFactory { get; } = loggerFactory;

    internal TimeProvider TimeProvider { get; } = timeProvider;
}

/// <summary>
/// Base común (ADR-007): hace el HTTP con el cliente compartido, valida y normaliza cada oferta,
/// descarta las inválidas registrándolas (SRC-008) y respeta la cancelación (SRC-007).
/// De una búsqueda solo salen <see cref="SourceResponseException"/>, <see cref="SourceRateLimitedException"/>
/// o la cancelación del llamador: cualquier otra falla se traduce (SRC-006).
/// </summary>
public abstract partial class JobSourceBase : IJobSource
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly TimeProvider _timeProvider;

    /// <summary>Inicializa la fuente.</summary>
    protected JobSourceBase(SourceDependencies dependencies)
    {
        ArgumentNullException.ThrowIfNull(dependencies);
        _httpClientFactory = dependencies.HttpClientFactory;
        _timeProvider = dependencies.TimeProvider;
        Logger = dependencies.LoggerFactory.CreateLogger(GetType());
    }

    /// <inheritdoc />
    public abstract SourceDescriptor Descriptor { get; }

    /// <summary>Logger de la fuente concreta.</summary>
    protected ILogger Logger { get; }

    /// <inheritdoc />
    public IAsyncEnumerable<JobPosting> SearchAsync(SourceQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        return EnumerateAsync(query, cancellationToken);
    }

    /// <summary>Lo que entrega el adaptador, sin validar; solo para la suite de contrato.</summary>
    internal IAsyncEnumerable<JobPosting> FetchUnvalidatedAsync(SourceQuery query, CancellationToken cancellationToken) =>
        FetchAsync(query, cancellationToken);

    /// <summary>Obtiene las ofertas crudas (sin validar) de la fuente.</summary>
    private protected abstract IAsyncEnumerable<JobPosting> FetchAsync(SourceQuery query, CancellationToken cancellationToken);

    /// <summary>
    /// Envía la petición por el cliente compartido y devuelve el cuerpo; un estado HTTP de error es
    /// <see cref="SourceResponseException"/>. Las demás fallas las traduce la enumeración.
    /// </summary>
    private protected Task<string> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        SendCoreAsync(request, Descriptor.Id, Descriptor.RateLimit, cancellationToken);

    /// <summary>
    /// Como <see cref="SendAsync"/>, pero con el límite propio de la consulta de estado (clave
    /// <c>&lt;id&gt;/status</c>, ADR-011): no consume el cupo de la búsqueda.
    /// </summary>
    private protected Task<string> SendStatusAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        StatusCheckPolicy policy = Descriptor.StatusCheck
            ?? throw new InvalidOperationException($"{Descriptor.Id} no declara StatusCheck.");
        return SendCoreAsync(request, StatusLimitKey(Descriptor.Id), policy.RateLimit, cancellationToken);
    }

    /// <summary>Clave del limitador para la consulta de estado de una fuente (ADR-011).</summary>
    internal static string StatusLimitKey(string sourceId) => $"{sourceId}/status";

    /// <summary>
    /// Ejecuta una operación que no es una búsqueda (la consulta de estado) con la misma traducción de
    /// fallas: solo sale <see cref="SourceResponseException"/>, <see cref="SourceRateLimitedException"/> o la
    /// cancelación del llamador (SRC-006).
    /// </summary>
    private protected async Task<T> TranslatingAsync<T>(Func<Task<T>> operation, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(operation);
        try
        {
            return await operation().ConfigureAwait(false);
        }
        catch (Exception ex) when (Translate(ex, cancellationToken) is { } translated)
        {
            throw translated;
        }
    }

    private async Task<string> SendCoreAsync(
        HttpRequestMessage request, string limitKey, RateLimitPolicy rateLimit, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        request.Options.Set(SourceRequest.SourceId, limitKey);
        request.Options.Set(SourceRequest.RateLimit, rateLimit);

        HttpClient client = _httpClientFactory.CreateClient(SourceRequest.HttpClientName);
        using (HttpResponseMessage response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false))
        {
            if (response.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
            {
                throw new SourceRateLimitedException(
                    Descriptor.Id, SourceRequest.RetryAfter(response, _timeProvider.GetUtcNow(), rateLimit.Window));
            }

            if (!response.IsSuccessStatusCode)
            {
                throw new SourceResponseException(Descriptor.Id, $"HTTP {(int)response.StatusCode}");
            }

            return await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Ejecuta <paramref name="map"/> y convierte cualquier fallo de interpretación en
    /// <see cref="SourceResponseException"/>; nunca escapa una excepción genérica (SRC-006).
    /// </summary>
    private protected List<JobPosting> MapSafely(Func<IEnumerable<JobPosting>> map)
    {
        ArgumentNullException.ThrowIfNull(map);
        try
        {
            return [.. map()];
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not SourceResponseException)
        {
            throw new SourceResponseException(Descriptor.Id, "no se pudo interpretar la respuesta", ex);
        }
    }

    private async IAsyncEnumerable<JobPosting> EnumerateAsync(
        SourceQuery query, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        string sourceId = Descriptor.Id;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        IAsyncEnumerator<JobPosting> fetched = FetchAsync(query, cancellationToken).GetAsyncEnumerator(cancellationToken);
        await using (fetched.ConfigureAwait(false))
        {
            while (true)
            {
                JobPosting? raw;
                try
                {
                    if (!await fetched.MoveNextAsync().ConfigureAwait(false))
                    {
                        break;
                    }

                    raw = fetched.Current;
                }
                catch (Exception ex) when (Translate(ex, cancellationToken) is { } translated)
                {
                    throw translated;
                }

                cancellationToken.ThrowIfCancellationRequested();
                JobPosting? posting = Accept(raw, sourceId, seen);
                if (posting is not null)
                {
                    yield return posting;
                }
            }
        }
    }

    /// <summary>Valida y normaliza una oferta; devuelve <c>null</c> si se descarta (SRC-008).</summary>
    private JobPosting? Accept(JobPosting? raw, string sourceId, HashSet<string> seen)
    {
        if (raw is null)
        {
            LogDiscarded(sourceId, null, "oferta nula");
            return null;
        }

        JobPosting? posting;
        string? rejection;
        IReadOnlyList<string> dropped;
        try
        {
            (posting, rejection, dropped) = JobPostingValidator.Normalize(raw, sourceId, _timeProvider.GetUtcNow());
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogDiscarded(sourceId, raw.ExternalId, $"no se pudo normalizar ({ex.GetType().Name})");
            return null;
        }

        if (posting is null)
        {
            LogDiscarded(sourceId, raw.ExternalId, rejection!);
            return null;
        }

        if (!seen.Add(posting.ExternalId))
        {
            LogDiscarded(sourceId, posting.ExternalId, "identificador externo repetido");
            return null;
        }

        foreach (string value in dropped)
        {
            LogDroppedValue(sourceId, posting.ExternalId, value);
        }

        return posting;
    }

    /// <summary>
    /// Traduce una falla a <see cref="SourceResponseException"/>; devuelve <c>null</c> para lo que
    /// sale tal cual: errores ya tipados y la cancelación pedida por el llamador.
    /// </summary>
    private SourceResponseException? Translate(Exception exception, CancellationToken cancellationToken)
    {
        if (exception is SourceResponseException or SourceRateLimitedException
            || (exception is OperationCanceledException && cancellationToken.IsCancellationRequested))
        {
            return null;
        }

        string detail = exception switch
        {
            TimeoutRejectedException or OperationCanceledException => "tiempo de espera agotado",
            BrokenCircuitException => "fuente no disponible (circuito abierto tras fallas seguidas)",
            HttpRequestException => "no se pudo conectar",
            _ => $"error inesperado ({exception.GetType().Name})",
        };
        return new SourceResponseException(Descriptor.Id, detail, exception);
    }

    [LoggerMessage(EventId = 1001, Level = LogLevel.Warning, Message = "Oferta descartada de {SourceId} ({ExternalId}): {Reason}")]
    private partial void LogDiscarded(string sourceId, string? externalId, string reason);

    [LoggerMessage(EventId = 1002, Level = LogLevel.Debug, Message = "Valor fuera de vocabulario quitado en {SourceId} ({ExternalId}): {Value}")]
    private partial void LogDroppedValue(string sourceId, string externalId, string value);
}
