using System.Net.Http.Json;
using JobFinder.Modules.Applications;
using JobFinder.Modules.Profiles.Definition;

namespace JobFinder.Modules.Tests.Applications;

/// <summary>Llamadas tipadas a la API de postulaciones.</summary>
internal static class ApplicationsApi
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static async Task<HttpResponseMessage> SendJsonAsync<T>(this HttpClient client, HttpMethod method, string path, T body)
    {
        using var request = new HttpRequestMessage(method, new Uri(path, UriKind.Relative)) { Content = JsonContent.Create(body, options: ProfileJson.Options) };
        return await client.SendAsync(request, Ct);
    }

    public static async Task<ApplicationDetail> OkAsync(this Task<HttpResponseMessage> call)
    {
        using HttpResponseMessage response = await call;
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync(Ct)}");
        }

        return (await response.Content.ReadFromJsonAsync<ApplicationDetail>(ProfileJson.Options, Ct))!;
    }

    public static Task<HttpResponseMessage> MarkAsync(this HttpClient client, MarkAppliedRequest request) =>
        client.SendJsonAsync(HttpMethod.Post, "/api/applications/from-posting", request);

    public static Task<HttpResponseMessage> ManualAsync(this HttpClient client, ManualApplicationRequest request) =>
        client.SendJsonAsync(HttpMethod.Post, "/api/applications", request);

    public static Task<HttpResponseMessage> StatusAsync(this HttpClient client, Guid id, Persistence.Applications.ApplicationStatus? status, string? note = null) =>
        client.SendJsonAsync(HttpMethod.Post, $"/api/applications/{id}/status", new ChangeStatusRequest(status, note));

    public static Task<HttpResponseMessage> NoteAsync(this HttpClient client, Guid id, string note) =>
        client.SendJsonAsync(HttpMethod.Post, $"/api/applications/{id}/notes", new AddNoteRequest(note));

    public static Task<HttpResponseMessage> PatchAsync(this HttpClient client, Guid id, UpdateApplicationRequest request) =>
        client.SendJsonAsync(HttpMethod.Patch, $"/api/applications/{id}", request);

    public static Task<HttpResponseMessage> PostEmptyAsync(this HttpClient client, string path) =>
        client.PostAsync(new Uri(path, UriKind.Relative), content: null, Ct);

    public static async Task<ApplicationDetail> DetailAsync(this HttpClient client, Guid id) =>
        await client.GetAsync(new Uri($"/api/applications/{id}", UriKind.Relative), Ct).OkAsync();

    public static async Task<List<ApplicationSummary>> ListAsync(this HttpClient client, string query = "")
    {
        using HttpResponseMessage response = await client.GetAsync(new Uri($"/api/applications{query}", UriKind.Relative), Ct);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<List<ApplicationSummary>>(ProfileJson.Options, Ct))!;
    }
}
