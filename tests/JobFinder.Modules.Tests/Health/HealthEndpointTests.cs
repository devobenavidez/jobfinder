using System.Net;
using System.Net.Http.Json;
using JobFinder.Modules.Health;
using JobFinder.Modules.Tests.Infrastructure;
using Testcontainers.PostgreSql;

namespace JobFinder.Modules.Tests.Health;

[Trait("Category", "Integration")]
public sealed class HealthEndpointTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder(PostgresImage.Tag).Build();

    public async ValueTask InitializeAsync() => await _postgres.StartAsync(TestContext.Current.CancellationToken);

    public async ValueTask DisposeAsync() => await _postgres.DisposeAsync();

    [Fact]
    public async Task Health_returns_healthy_when_database_is_up()
    {
        await using ApiFactory factory = new(_postgres.GetConnectionString());
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync(
            new Uri("/health", UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        HealthResponse? body = await response.Content.ReadFromJsonAsync<HealthResponse>(TestContext.Current.CancellationToken);
        body.Should().NotBeNull();
        body!.Status.Should().Be(HealthState.Healthy);
        body.Database.Should().Be(HealthState.Healthy);
    }
}
