using System.Text.Json;
using JobFinder.Modules.Tests.Infrastructure;

namespace JobFinder.Modules.Tests.Health;

public sealed class OpenApiDocumentTests
{
    [Fact]
    public async Task OpenApi_document_contains_health_endpoint()
    {
        // Sin base de datos: servir el documento no debe abrir conexiones.
        await using ApiFactory factory = new("Host=127.0.0.1;Port=1;Database=none;Username=none");
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync(
            new Uri("/openapi/v1.json", UriKind.Relative), TestContext.Current.CancellationToken);

        response.IsSuccessStatusCode.Should().BeTrue();
        using JsonDocument document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        JsonElement health = document.RootElement.GetProperty("paths").GetProperty("/health").GetProperty("get");
        health.GetProperty("operationId").GetString().Should().Be("GetHealth");
    }

    [Fact]
    public async Task PRF_008_schema_endpoint_is_in_openapi()
    {
        await using ApiFactory factory = new("Host=127.0.0.1;Port=1;Database=none;Username=none");
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync(
            new Uri("/openapi/v1.json", UriKind.Relative), TestContext.Current.CancellationToken);

        using JsonDocument document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        JsonElement paths = document.RootElement.GetProperty("paths");
        paths.GetProperty("/api/profiles/schema").GetProperty("get").GetProperty("operationId").GetString().Should().Be("GetProfileSchema");
        paths.GetProperty("/api/profiles/catalog").GetProperty("get").GetProperty("operationId").GetString().Should().Be("GetProfileCatalog");
    }
}
