using System.Net;
using System.Net.Http.Json;
using JobFinder.Modules.AgentBridge;

namespace JobFinder.Modules.Tests.AgentBridge;

/// <summary>Llamadas tipadas a la API de análisis.</summary>
internal static class AnalysesApi
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static async Task<HttpResponseMessage> CreateAnalysisAsync(this HttpClient client, CreateAnalysisRequest request) =>
        await client.PostAsJsonAsync("/api/analyses", request, AgentJson.Options, Ct).ConfigureAwait(false);

    public static async Task<AgentAnalysisSummary> AnalysisCreatedAsync(this Task<HttpResponseMessage> call)
    {
        using HttpResponseMessage response = await call.ConfigureAwait(false);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<AgentAnalysisSummary>(AgentJson.Options, Ct).ConfigureAwait(false))!;
    }

    public static async Task<AgentAnalysisSummary> AnalysisOkAsync(this Task<HttpResponseMessage> call)
    {
        using HttpResponseMessage response = await call.ConfigureAwait(false);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<AgentAnalysisSummary>(AgentJson.Options, Ct).ConfigureAwait(false))!;
    }
}
