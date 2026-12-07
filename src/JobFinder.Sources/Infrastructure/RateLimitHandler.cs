using JobFinder.Sources.Abstractions;
using Microsoft.Extensions.Options;

namespace JobFinder.Sources.Infrastructure;

/// <summary>
/// Va dentro del handler de resiliencia, así cada intento pasa por aquí:
/// <list type="bullet">
/// <item>impone el <c>User-Agent</c> configurado, pise lo que pise el adaptador (SRC-011);</item>
/// <item>rechaza la petición que no viene de una fuente, porque no tendría límite (SRC-010);</item>
/// <item>consume cupo y, sin cupo, corta con <see cref="SourceRateLimitedException"/>, que no es
/// transitoria y no se reintenta (SRC-010); si el consumo no se puede guardar, la llamada no sale
/// (SRC-013);</item>
/// <item>si la fuente responde <c>429</c>, bloquea la fuente hasta que pase su <c>Retry-After</c>,
/// así la búsqueda siguiente no la vuelve a llamar antes (SRC-010).</item>
/// </list>
/// </summary>
internal sealed class RateLimitHandler(SourceRateLimiter limiter, IOptions<SourcesOptions> options, TimeProvider timeProvider) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (!request.Options.TryGetValue(SourceRequest.SourceId, out string? sourceId)
            || !request.Options.TryGetValue(SourceRequest.RateLimit, out RateLimitPolicy? policy))
        {
            throw new InvalidOperationException(
                "Petición por el cliente de fuentes sin identificar la fuente: toda llamada debe salir de JobSourceBase.");
        }

        request.Headers.Remove("User-Agent");
        request.Headers.TryAddWithoutValidation("User-Agent", options.Value.UserAgent);

        (bool acquired, TimeSpan retryAfter) = await limiter.TryAcquireAsync(sourceId, policy, cancellationToken).ConfigureAwait(false);
        if (!acquired)
        {
            throw new SourceRateLimitedException(sourceId, retryAfter);
        }

        HttpResponseMessage response = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (response.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
        {
            DateTimeOffset now = timeProvider.GetUtcNow();
            await limiter.BlockUntilAsync(sourceId, now + SourceRequest.RetryAfter(response, now, policy.Window), cancellationToken).ConfigureAwait(false);
        }

        return response;
    }
}
