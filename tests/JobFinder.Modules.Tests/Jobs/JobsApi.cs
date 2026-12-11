using System.Net.Http.Json;
using JobFinder.Modules.AgentBridge;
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
    private readonly string _agentRoot = Path.Combine(Path.GetTempPath(), $"selrole-agent-{Guid.NewGuid():N}");
    private Factory? _factory;

    /// <summary>Raíz temporal del puente al agente para este fixture (inbox + outbox).</summary>
    public string AgentRoot => _agentRoot;

    /// <summary>Carpeta del inbox en este fixture; los tests la inspeccionan para AGT-005.</summary>
    public string AgentInboxDir => Path.Combine(_agentRoot, "inbox");

    /// <summary>Carpeta del outbox; los tests la escriben para simular al agente (Fase D wacher).</summary>
    public string AgentOutboxDir => Path.Combine(_agentRoot, "outbox");

    /// <summary>Carpeta de archivados tras cancelación (AGT-009).</summary>
    public string AgentDeletedDir => Path.Combine(_agentRoot, "archive", "deleted");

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

        // Entre tests el inbox, outbox y archive/deleted se vacían (son datos del fixture).
        foreach (string dir in new[] { AgentInboxDir, AgentOutboxDir, AgentDeletedDir })
        {
            if (Directory.Exists(dir))
            {
                foreach (string file in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
                {
                    File.Delete(file);
                }
            }
        }
    }

    public async ValueTask InitializeAsync()
    {
        await _postgres.StartAsync(TestContext.Current.CancellationToken);
        Directory.CreateDirectory(AgentInboxDir);
        Directory.CreateDirectory(AgentOutboxDir);
        _factory = new Factory(_postgres.GetConnectionString(), Clock, Sources, _agentRoot);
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

        if (Directory.Exists(_agentRoot))
        {
            try
            {
                Directory.Delete(_agentRoot, recursive: true);
            }
            catch (IOException)
            {
                // Mejor dejarla huérfana en %TEMP% que hacer fallar el test suite.
            }
        }
    }

    private sealed class Factory(string connectionString, TimeProvider clock, IReadOnlyList<ScriptedSource> sources, string agentRoot)
        : WebApplicationFactory<Program>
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
                // El watcher del puente al agente: los tests invocan AgentResultProcessor directo
                // para no depender del FileSystemWatcher ni del PeriodicTimer.
                services.Remove(services.Single(d => d.ImplementationType == typeof(AgentResultWatcher)));
                services.RemoveAll<IJobSource>();
                foreach (ScriptedSource source in sources)
                {
                    services.AddSingleton<IJobSource>(source);
                }

                // Puente al agente: usamos esquema y plantilla del repo, pero el inbox/outbox
                // apunta a un temp exclusivo del fixture para no ensuciar el árbol de trabajo.
                string repoRoot = RepoRoot();
                AgentPaths testPaths = new(
                    InboxDir: Path.Combine(agentRoot, "inbox"),
                    OutboxDir: Path.Combine(agentRoot, "outbox"),
                    SchemaPath: Path.Combine(repoRoot, "agent", "schemas", "match.v1.schema.json"),
                    TemplatePath: Path.Combine(repoRoot, "agent", "templates", "match.v1.md"));
                services.Remove(services.Single(d => d.ServiceType == typeof(AgentPaths)));
                services.AddSingleton(testPaths);
            });
        }

        private static string RepoRoot()
        {
            DirectoryInfo? dir = new(AppContext.BaseDirectory);
            while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "JobFinder.slnx")))
            {
                dir = dir.Parent;
            }

            return dir?.FullName ?? throw new InvalidOperationException("No se encontró la raíz del repo.");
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
