using System.Net;
using System.Reflection;
using JobFinder.Sources.Abstractions;
using JobFinder.Sources.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Http.Resilience;

namespace JobFinder.Sources;

/// <summary>Registro de las fuentes y su infraestructura (ADR-007).</summary>
public static class SourcesServiceCollectionExtensions
{
    /// <summary>
    /// Registra por escaneo todo <see cref="IJobSource"/> concreto de <paramref name="assemblies"/>
    /// (por defecto, <c>JobFinder.Sources</c>) (SRC-012), el cliente HTTP compartido con resiliencia,
    /// el limitador por fuente (SRC-010) y <see cref="SourcesOptions"/> validado al arrancar (SRC-011).
    /// </summary>
    public static IServiceCollection AddJobSources(
        this IServiceCollection services, IConfiguration configuration, params Assembly[] assemblies)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<SourcesOptions>()
            .Bind(configuration.GetSection(SourcesOptions.SectionName))
            .Validate(o => SourcesOptions.IsValidUserAgent(o.UserAgent),
                "Sources:UserAgent es obligatorio y solo admite tokens Nombre/versión, sin datos personales (correo, URL ni dominio).")
            .ValidateOnStart();

        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<ISourceRateLimitStore, InMemorySourceRateLimitStore>();
        services.TryAddSingleton<SourceRateLimiter>();
        services.TryAddSingleton<SourceDependencies>();
        services.TryAddTransient<RateLimitHandler>();

        // Un circuito por dominio: si una fuente falla seguido, no se corta a las demás.
        // RateLimitHandler va después, o sea dentro de la resiliencia: ve cada intento.
        services.AddHttpClient(SourceRequest.HttpClientName)
            .AddStandardResilienceHandler(o =>
            {
                // Un 429 es "límite alcanzado" (SRC-010): no se reintenta ni cuenta como falla del circuito.
                o.Retry.ShouldHandle = args => ValueTask.FromResult(IsFailure(args.Outcome));
                o.CircuitBreaker.ShouldHandle = args => ValueTask.FromResult(IsFailure(args.Outcome));
            })
            .SelectPipelineByAuthority();
        services.AddHttpClient(SourceRequest.HttpClientName)
            .AddHttpMessageHandler<RateLimitHandler>();

        Assembly[] scanned = assemblies.Length > 0 ? assemblies : [typeof(JobSourceBase).Assembly];
        foreach (Type type in scanned.SelectMany(a => a.GetTypes()).Where(IsConcreteSource).Distinct())
        {
            services.TryAddEnumerable(ServiceDescriptor.Singleton(typeof(IJobSource), type));
        }

        return services;
    }

    private static bool IsFailure(Polly.Outcome<HttpResponseMessage> outcome) =>
        outcome.Result?.StatusCode != HttpStatusCode.TooManyRequests && HttpClientResiliencePredicates.IsTransient(outcome);

    private static bool IsConcreteSource(Type type) =>
        type is { IsClass: true, IsAbstract: false, IsGenericTypeDefinition: false }
        && typeof(IJobSource).IsAssignableFrom(type);
}
