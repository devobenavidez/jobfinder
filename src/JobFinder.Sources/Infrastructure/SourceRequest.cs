using JobFinder.Sources.Abstractions;

namespace JobFinder.Sources.Infrastructure;

/// <summary>Marcas que la clase base pone en cada petición para la infraestructura (ADR-007).</summary>
public static class SourceRequest
{
    /// <summary>Nombre del cliente HTTP compartido por todas las fuentes.</summary>
    public const string HttpClientName = "job-sources";

    /// <summary>Id de la fuente que hace la petición.</summary>
    public static readonly HttpRequestOptionsKey<string> SourceId = new("jobfinder.source-id");

    /// <summary>Límite de llamadas de esa fuente.</summary>
    public static readonly HttpRequestOptionsKey<RateLimitPolicy> RateLimit = new("jobfinder.rate-limit");

    /// <summary>
    /// Espera que pide un <c>429</c> en <c>Retry-After</c> (segundos o fecha); si no la dice o ya
    /// pasó, la ventana declarada de la fuente.
    /// </summary>
    public static TimeSpan RetryAfter(HttpResponseMessage response, DateTimeOffset now, TimeSpan declaredWindow)
    {
        ArgumentNullException.ThrowIfNull(response);
        TimeSpan? requested = response.Headers.RetryAfter switch
        {
            { Delta: { } delta } => delta,
            { Date: { } date } => date - now,
            _ => null,
        };
        return requested is { } value && value > TimeSpan.Zero ? value : declaredWindow;
    }
}
