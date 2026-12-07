using System.Reflection;
using JobFinder.Sources.Abstractions;
using JobFinder.Sources.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using Microsoft.Extensions.Time.Testing;

namespace JobFinder.Sources.ContractTests.Contract;

/// <summary>
/// Contenedor real de fuentes (<see cref="SourcesServiceCollectionExtensions.AddJobSources"/>) con
/// el handler primario reemplazado por <see cref="FixtureHandler"/>, reloj falso y logger falso.
/// </summary>
public sealed class SourceTestHost : IDisposable
{
    private readonly ServiceProvider _provider;

    public SourceTestHost(FixtureHandler handler, IDictionary<string, string?>? settings = null,
        Action<HttpStandardResilienceOptions>? resilience = null,
        params Assembly[] assemblies)
        : this(handler, store: null, settings, resilience, assemblies)
    {
    }

    /// <summary>Host con un almacén del limitador propio: otro host con el mismo almacén es un "reinicio" (SRC-013).</summary>
    public SourceTestHost(FixtureHandler handler, ISourceRateLimitStore store)
        : this(handler, store, settings: null, resilience: null, [])
    {
    }

    private SourceTestHost(FixtureHandler handler, ISourceRateLimitStore? store, IDictionary<string, string?>? settings,
        Action<HttpStandardResilienceOptions>? resilience, Assembly[] assemblies)
    {
        Handler = handler;
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(settings ?? new Dictionary<string, string?>()).Build();
        var services = new ServiceCollection();
        services.AddLogging(b => b.AddFakeLogging().SetMinimumLevel(LogLevel.Debug));
        services.AddSingleton<TimeProvider>(Clock);
        if (store is not null)
        {
            services.AddSingleton(store);
        }

        services.AddJobSources(configuration, assemblies.Length > 0 ? assemblies : [typeof(SourceTestHost).Assembly]);
        services.AddHttpClient(SourceRequest.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => handler);
        services.PostConfigure<HttpStandardResilienceOptions>($"{SourceRequest.HttpClientName}-standard", o =>
        {
            o.Retry.Delay = TimeSpan.Zero;
            o.Retry.UseJitter = false;
            resilience?.Invoke(o);
        });
        _provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
    }

    public FixtureHandler Handler { get; }

    public FakeTimeProvider Clock { get; } = new(new DateTimeOffset(2026, 12, 6, 12, 0, 0, TimeSpan.Zero));

    public IServiceProvider Services => _provider;

    public FakeLogCollector Logs => _provider.GetFakeLogCollector();

    public TSource Source<TSource>() where TSource : IJobSource =>
        _provider.GetServices<IJobSource>().OfType<TSource>().Single();

    public static async Task<List<JobPosting>> CollectAsync(IJobSource source, SourceQuery query, CancellationToken cancellationToken = default)
    {
        var postings = new List<JobPosting>();
        await foreach (JobPosting posting in source.SearchAsync(query, cancellationToken))
        {
            postings.Add(posting);
        }

        return postings;
    }

    public void Dispose() => _provider.Dispose();
}
