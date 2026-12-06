using System.Net;
using System.Net.Http.Json;
using JobFinder.Modules.Health;
using JobFinder.Modules.Tests.Infrastructure;

namespace JobFinder.Modules.Tests.Health;

/// <summary>
/// No necesita Docker: apunta a un puerto donde no hay nada. Por eso no lleva la categoría
/// Integration y corre también con verify -Fast.
/// </summary>
public sealed class HealthWithoutDatabaseTests
{
    [Fact]
    public async Task Health_returns_503_when_database_is_down()
    {
        await using ApiFactory factory = new("Host=127.0.0.1;Port=1;Database=none;Username=none;Timeout=2");
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync(
            new Uri("/health", UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        HealthResponse? body = await response.Content.ReadFromJsonAsync<HealthResponse>(TestContext.Current.CancellationToken);
        body.Should().NotBeNull();
        body!.Status.Should().Be(HealthState.Unhealthy);
        body.Database.Should().Be(HealthState.Unhealthy);
    }
}
