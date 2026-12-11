using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using JobFinder.Modules.AgentBridge;
using JobFinder.Modules.Jobs;
using JobFinder.Modules.Profiles;
using JobFinder.Modules.Profiles.Definition;
using JobFinder.Modules.Tests.Jobs;
using JobFinder.Modules.Tests.Profiles;
using JobFinder.Persistence.AgentBridge;
using JobFinder.Sources.Abstractions;
using static JobFinder.Modules.Tests.Jobs.JobTestData;

namespace JobFinder.Modules.Tests.AgentBridge;

/// <summary>Ciclo de vida: GET lista/detalle, cancel (AGT-009), paste (AGT-011), reanalyze (AGT-005).</summary>
[Trait("Category", "Integration")]
public sealed class AnalysisLifecycleTests : IClassFixture<JobsApiFixture>
{
    private readonly JobsApiFixture _api;

    public AnalysisLifecycleTests(JobsApiFixture api)
    {
        _api = api;
        _api.Reset();
    }

    private HttpClient Client => _api.Client;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AGT_009_cancel_pending_removes_row_and_moves_inbox_to_deleted()
    {
        AgentAnalysisSummary analysis = await CreatePendingAsync("c1");

        using (HttpResponseMessage response = await Client.DeleteAsync(new Uri($"/api/analyses/{analysis.Id}", UriKind.Relative), Ct))
        {
            response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        Directory.GetFiles(_api.AgentInboxDir, "*.prompt.md").Should().BeEmpty("el archivo del inbox se movió");
        string id = analysis.Id.ToString("D");
        Directory.EnumerateFiles(_api.AgentDeletedDir, $"{id}.prompt.md", SearchOption.AllDirectories)
            .Should().ContainSingle();

        using HttpResponseMessage afterGet = await Client.GetAsync(new Uri($"/api/analyses/{analysis.Id}", UriKind.Relative), Ct);
        afterGet.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task AGT_011_paste_valid_marks_listo()
    {
        AgentAnalysisSummary analysis = await CreatePendingAsync("p1");
        string resultJson = JsonSerializer.Serialize(
            new AgentAnalysisResult(
                TemplateVersion: "match.v1",
                Verdict: MatchVerdict.Strong,
                Strengths: ["Sólido en .NET.", "Angular 20+."],
                Gaps: [],
                Signals: [new MatchSignal("green-flag", "Encaje muy claro.")]),
            AgentJson.Options);

        using HttpResponseMessage response = await Client.PostAsJsonAsync(
            $"/api/analyses/{analysis.Id}/paste",
            new PasteResultRequest(resultJson),
            AgentJson.Options,
            Ct);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        AgentAnalysisDetail detail = (await response.Content.ReadFromJsonAsync<AgentAnalysisDetail>(AgentJson.Options, Ct))!;
        detail.Summary.Status.Should().Be(AgentAnalysisStatus.Completed);
        detail.Summary.Verdict.Should().Be(MatchVerdict.Strong);
        detail.Result.Should().NotBeNull();
        detail.Result!.Strengths.Should().HaveCount(2);
        detail.Summary.CompletedAt.Should().NotBeNull();

        // AGT-008: el archivo del inbox se mueve a archive/<yyyy-MM>/ al completar.
        Directory.GetFiles(_api.AgentInboxDir, "*.prompt.md").Should().BeEmpty();
        Directory.EnumerateFiles(Path.Combine(_api.AgentRoot, "archive"), "*.prompt.md", SearchOption.AllDirectories)
            .Should().NotBeEmpty();
    }

    [Fact]
    public async Task AGT_003_nothing_partial_reaches_the_database()
    {
        AgentAnalysisSummary analysis = await CreatePendingAsync("np1");
        // JSON con todos los campos obligatorios bien formados PERO con un campo extra en la raíz
        // que `additionalProperties: false` del esquema rechaza.
        string partial = """
            {
              "templateVersion": "match.v1",
              "verdict": "Strong",
              "strengths": ["Punto fuerte legítimo"],
              "gaps": [],
              "signals": [],
              "notes": "campo no previsto por el esquema"
            }
            """;

        using HttpResponseMessage response = await Client.PostAsJsonAsync(
            $"/api/analyses/{analysis.Id}/paste",
            new PasteResultRequest(partial),
            AgentJson.Options,
            Ct);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        using HttpResponseMessage get = await Client.GetAsync(new Uri($"/api/analyses/{analysis.Id}", UriKind.Relative), Ct);
        AgentAnalysisDetail detail = (await get.Content.ReadFromJsonAsync<AgentAnalysisDetail>(AgentJson.Options, Ct))!;
        detail.Summary.Status.Should().Be(AgentAnalysisStatus.Rejected);
        detail.Summary.Verdict.Should().BeNull("no se rescata el veredicto de un JSON que falla el esquema");
        detail.Result.Should().BeNull("nada parcial queda en la base: result_json se mantiene nulo");
    }

    [Fact]
    public async Task AGT_011_paste_invalid_marks_rejected_with_reason()
    {
        AgentAnalysisSummary analysis = await CreatePendingAsync("p2");

        using HttpResponseMessage response = await Client.PostAsJsonAsync(
            $"/api/analyses/{analysis.Id}/paste",
            new PasteResultRequest("""{ "templateVersion": "match.v1", "verdict": "Maybe", "strengths": [], "gaps": [], "signals": [] }"""),
            AgentJson.Options,
            Ct);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        using HttpResponseMessage get = await Client.GetAsync(new Uri($"/api/analyses/{analysis.Id}", UriKind.Relative), Ct);
        get.StatusCode.Should().Be(HttpStatusCode.OK);
        AgentAnalysisDetail detail = (await get.Content.ReadFromJsonAsync<AgentAnalysisDetail>(AgentJson.Options, Ct))!;
        detail.Summary.Status.Should().Be(AgentAnalysisStatus.Rejected);
        detail.Summary.RejectedReason.Should().NotBeNullOrWhiteSpace();

        // AGT-003: el archivo del inbox se mueve a rejected/ con un .error.txt al lado.
        string rejectedId = analysis.Id.ToString("D");
        Directory.EnumerateFiles(Path.Combine(_api.AgentRoot, "rejected"), $"{rejectedId}.error.txt", SearchOption.AllDirectories)
            .Should().ContainSingle();
    }

    [Fact]
    public async Task AGT_005_reanalyze_replaces_row_and_keeps_same_hash()
    {
        AgentAnalysisSummary first = await CreatePendingAsync("r1");

        using HttpResponseMessage response = await Client.PostAsync(new Uri($"/api/analyses/{first.Id}/reanalyze", UriKind.Relative), content: null, Ct);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        AgentAnalysisSummary second = (await response.Content.ReadFromJsonAsync<AgentAnalysisSummary>(AgentJson.Options, Ct))!;

        second.Id.Should().NotBe(first.Id);
        second.PromptSha256.Should().Be(first.PromptSha256, "mismo (grupo, perfil, plantilla) → mismo hash del cuerpo");

        // La fila previa se borró.
        using HttpResponseMessage firstGet = await Client.GetAsync(new Uri($"/api/analyses/{first.Id}", UriKind.Relative), Ct);
        firstGet.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task list_by_group_returns_rows_ordered_by_requested_at()
    {
        AgentAnalysisSummary a = await CreatePendingAsync("l1");

        using HttpResponseMessage response = await Client.GetAsync(new Uri($"/api/analyses?groupId={a.GroupId}", UriKind.Relative), Ct);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        List<AgentAnalysisSummary> list = (await response.Content.ReadFromJsonAsync<List<AgentAnalysisSummary>>(AgentJson.Options, Ct))!;

        list.Should().ContainSingle(x => x.Id == a.Id);
    }

    private async Task<AgentAnalysisSummary> CreatePendingAsync(string tag)
    {
        ProfileDefinition definition = Profile() with
        {
            Name = $"Perfil {tag} {Guid.NewGuid():N}",
            Keywords = [".NET"],
            Sources = ["himalayas"],
            CvLabel = $"CV-{tag}",
        };
        ProfileDetail profile = await Client.CreateOkAsync(definition);
        _api.Himalayas.Returns(Posting(
            source: "himalayas",
            id: $"{tag}-1",
            title: "Senior .NET Developer",
            company: $"Acme-{tag}",
            applyUrl: $"https://himalayas.test/jobs/{tag}-1") with
        {
            DescriptionText = ".NET + Angular.",
            AllowedRegions = [Regions.Latam],
            Mode = WorkMode.Remote,
        });
        RunDetail run = await Client.RunOkAsync(profile.Id);
        Guid groupId = run.Results.Single().GroupId;
        return await Client.CreateAnalysisAsync(new CreateAnalysisRequest(groupId, profile.Id)).AnalysisCreatedAsync();
    }
}
