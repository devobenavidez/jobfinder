using System.Net.Http.Json;
using JobFinder.Modules.Jobs;
using JobFinder.Modules.Profiles.Definition;
using JobFinder.Modules.Tests.Infrastructure;
using JobFinder.Persistence;
using JobFinder.Sources.Abstractions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using Testcontainers.PostgreSql;

namespace JobFinder.Modules.Tests.Jobs;

/// <summary>
/// API con Postgres y las cuatro fuentes reemplazadas por <see cref="ScriptedSource"/> con el caché
/// que declaran las reales (docs/sources.md, ADR-009).
/// </summary>
public sealed class JobsApiFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder(PostgresImage.Tag).Build();
    private Factory? _factory;

    public FakeTimeProvider Clock { get; } = new(new DateTimeOffset(2026, 12, 6, 12, 0, 0, TimeSpan.Zero));

    public ScriptedSource Himalayas { get; } = new("himalayas", new CachePolicy(TimeSpan.FromHours(1), null));

    public ScriptedSource GetOnBoard { get; } = new("getonbrd", new CachePolicy(TimeSpan.FromHours(1), TimeSpan.FromHours(24)));

    /// <summary>Con consulta de estado en lotes de 2 (SRC-016), para probar el reparto en lotes.</summary>
    public ScriptedStatusSource Jobicy { get; } = new("jobicy", new CachePolicy(TimeSpan.FromHours(1), null),
        new StatusCheckPolicy(2, new RateLimitPolicy(10, TimeSpan.FromHours(1)), AvoidMinuteZero: true));

    /// <summary>Con listado completo (ADR-011): lo que falta en una respuesta nueva está cerrado.</summary>
    public ScriptedSource Remotive { get; } = new("remotive", new CachePolicy(TimeSpan.FromHours(6), null), listingIsComplete: true);

    public IReadOnlyList<ScriptedSource> Sources => [Himalayas, GetOnBoard, Jobicy, Remotive];

    public HttpClient Client { get; private set; } = null!;

    public IServiceProvider Services => _factory!.Services;

    /// <summary>Fuentes sin llamadas ni respuestas y reloj adelantado un día: cada test empieza sin caché fresco.</summary>
    public void Reset()
    {
        foreach (ScriptedSource source in Sources)
        {
            source.Reset();
        }

        Clock.Advance(TimeSpan.FromDays(3));
        Clock.SetLocalTimeZone(TimeZoneInfo.Utc);
    }

    public async ValueTask InitializeAsync()
    {
        await _postgres.StartAsync(TestContext.Current.CancellationToken);
        _factory = new Factory(_postgres.GetConnectionString(), Clock, Sources);
        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<JobFinderDbContext>().Database.MigrateAsync(TestContext.Current.CancellationToken);
        }

        Client = _factory.CreateClient();
    }

    public async ValueTask DisposeAsync()
    {
        Client?.Dispose();
        if (_factory is not null)
        {
            await _factory.DisposeAsync();
        }

        await _postgres.DisposeAsync();
    }

    private sealed class Factory(string connectionString, TimeProvider clock, IReadOnlyList<ScriptedSource> sources) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("ConnectionStrings:JobFinder", connectionString);
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton(clock);
                // Sin la pasada de cada hora: con el reloj falso compartido correría entre tests y
                // ocultaría si el retiro ocurre al buscar. JOB_011_removal_runs_at_startup crea la suya.
                ServiceDescriptor retirement = services.Single(d => d.ImplementationType == typeof(PostingRetirementService));
                services.Remove(retirement);
                // Igual con la revisión de estado: los tests la corren a mano (JOB_016_status_pass_…).
                services.Remove(services.Single(d => d.ImplementationType == typeof(PostingStatusCheckService)));
                services.RemoveAll<IJobSource>();
                foreach (ScriptedSource source in sources)
                {
                    services.AddSingleton<IJobSource>(source);
                }
            });
        }
    }
}

/// <summary>Llamadas tipadas a la API de búsquedas.</summary>
internal static class JobsApi
{
    public static async Task<HttpResponseMessage> RunAsync(this HttpClient client, Guid profileId) =>
        await client.PostAsync(new Uri($"/api/profiles/{profileId}/runs", UriKind.Relative), content: null, TestContext.Current.CancellationToken);

    public static async Task<RunDetail> RunOkAsync(this HttpClient client, Guid profileId)
    {
        using HttpResponseMessage response = await client.RunAsync(profileId);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<RunDetail>(ProfileJson.Options, TestContext.Current.CancellationToken))!;
    }
}
