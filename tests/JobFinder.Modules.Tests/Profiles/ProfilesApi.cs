using System.Net.Http.Json;
using System.Text.Json;
using JobFinder.Modules.Profiles;
using JobFinder.Modules.Profiles.Definition;
using JobFinder.Modules.Tests.Infrastructure;
using JobFinder.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Testcontainers.PostgreSql;

namespace JobFinder.Modules.Tests.Profiles;

/// <summary>Un Postgres y una API por clase de test, con la migración aplicada y reloj falso.</summary>
public sealed class ProfilesApiFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder(PostgresImage.Tag).Build();
    private Factory? _factory;

    public FakeTimeProvider Clock { get; } = new(new DateTimeOffset(2026, 12, 6, 12, 0, 0, TimeSpan.Zero));

    public HttpClient Client { get; private set; } = null!;

    public IServiceProvider Services => _factory!.Services;

    public async ValueTask InitializeAsync()
    {
        await _postgres.StartAsync(TestContext.Current.CancellationToken);
        _factory = new Factory(_postgres.GetConnectionString(), Clock);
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

    private sealed class Factory(string connectionString, TimeProvider clock) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("ConnectionStrings:JobFinder", connectionString);
            builder.ConfigureTestServices(services => services.AddSingleton(clock));
        }
    }
}

/// <summary>Llamadas tipadas a la API de perfiles.</summary>
internal static class ProfilesApi
{
    public static async Task<HttpResponseMessage> CreateAsync(this HttpClient client, ProfileDefinition definition) =>
        await client.PostAsJsonAsync(new Uri("/api/profiles", UriKind.Relative), definition, ProfileJson.Options, TestContext.Current.CancellationToken);

    public static async Task<ProfileDetail> CreateOkAsync(this HttpClient client, ProfileDefinition definition)
    {
        using HttpResponseMessage response = await client.CreateAsync(definition);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ProfileDetail>(ProfileJson.Options, TestContext.Current.CancellationToken))!;
    }

    public static async Task<HttpResponseMessage> UpdateAsync(this HttpClient client, Guid id, ProfileDefinition definition) =>
        await client.PutAsJsonAsync(new Uri($"/api/profiles/{id}", UriKind.Relative), definition, ProfileJson.Options, TestContext.Current.CancellationToken);

    public static async Task<UpdateProfileResponse> UpdateOkAsync(this HttpClient client, Guid id, ProfileDefinition definition)
    {
        using HttpResponseMessage response = await client.UpdateAsync(id, definition);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<UpdateProfileResponse>(ProfileJson.Options, TestContext.Current.CancellationToken))!;
    }

    public static async Task<T> GetOkAsync<T>(this HttpClient client, string path)
    {
        using HttpResponseMessage response = await client.GetAsync(new Uri(path, UriKind.Relative), TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<T>(ProfileJson.Options, TestContext.Current.CancellationToken))!;
    }

    public static async Task<HttpResponseMessage> PostAsync(this HttpClient client, string path) =>
        await client.PostAsync(new Uri(path, UriKind.Relative), content: null, TestContext.Current.CancellationToken);

    public static async Task<JsonElement> ProblemAsync(this HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
}
