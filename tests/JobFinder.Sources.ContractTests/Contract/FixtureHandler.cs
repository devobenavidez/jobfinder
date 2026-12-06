using System.Net;

namespace JobFinder.Sources.ContractTests.Contract;

/// <summary>Handler HTTP falso: responde desde fixtures en disco y registra las peticiones.</summary>
public sealed class FixtureHandler : HttpMessageHandler
{
    private readonly Queue<Func<HttpResponseMessage>> _scripted = new();
    private readonly string _sourceId;
    private readonly string _fixture;

    /// <summary>
    /// Sirve <paramref name="fixture"/> de la carpeta de la fuente. Si el host de la petición es
    /// <c>&lt;id&gt;.test</c> y existe esa carpeta, sirve el fixture de esa fuente.
    /// </summary>
    public FixtureHandler(string sourceId, string fixture)
    {
        _sourceId = sourceId;
        _fixture = fixture;
    }

    public List<HttpRequestMessage> Requests { get; } = [];

    public int Calls => Requests.Count;

    public static string FixturePath(string sourceId, string fixture) =>
        Path.Combine(AppContext.BaseDirectory, "Fixtures", sourceId, fixture);

    /// <summary>Encola respuestas que se devuelven antes del fixture (por ejemplo, un 503).</summary>
    public FixtureHandler Then(HttpStatusCode status) => Then(() => new HttpResponseMessage(status));

    /// <summary>Encola una respuesta armada por el test.</summary>
    public FixtureHandler Then(Func<HttpResponseMessage> response)
    {
        _scripted.Enqueue(response);
        return this;
    }

    /// <summary>Encola un fallo: la petición lanza <paramref name="exception"/>.</summary>
    public FixtureHandler ThenThrow(Exception exception) => Then(() => throw exception);

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Requests.Add(request);
        HttpResponseMessage response = _scripted.Count > 0 ? _scripted.Dequeue()() : Json(File.ReadAllText(PathFor(request)));
        return Task.FromResult(response);
    }

    private string PathFor(HttpRequestMessage request)
    {
        string host = request.RequestUri?.Host ?? string.Empty;
        string byHost = host.EndsWith(".test", StringComparison.Ordinal) ? FixturePath(host[..^".test".Length], _fixture) : string.Empty;
        return File.Exists(byHost) ? byHost : FixturePath(_sourceId, _fixture);
    }

    private static HttpResponseMessage Json(string body) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json"),
    };
}
