using System.Net;
using System.Net.Http.Json;
using JobFinder.Modules.AgentBridge;
using JobFinder.Modules.Applications;
using JobFinder.Modules.Jobs;
using JobFinder.Modules.Profiles;
using JobFinder.Modules.Profiles.Definition;
using JobFinder.Modules.Tests.Applications;
using JobFinder.Modules.Tests.Jobs;
using JobFinder.Modules.Tests.Profiles;
using JobFinder.Sources.Abstractions;
using static JobFinder.Modules.Tests.Jobs.JobTestData;

namespace JobFinder.Modules.Tests.AgentBridge;

/// <summary>El puente nunca toca postulaciones ni ejecuciones (AGT-006).</summary>
[Trait("Category", "Integration")]
public sealed class AnalysisIsolationTests : IClassFixture<JobsApiFixture>
{
    private readonly JobsApiFixture _api;

    public AnalysisIsolationTests(JobsApiFixture api)
    {
        _api = api;
        _api.Reset();
    }

    private HttpClient Client => _api.Client;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AGT_006_analysis_does_not_change_applications()
    {
        ProfileDefinition definition = Profile() with
        {
            Name = $"Perfil iso {Guid.NewGuid():N}",
            Keywords = [".NET"],
            Sources = ["himalayas"],
            CvLabel = "CV-iso",
        };
        ProfileDetail profile = await Client.CreateOkAsync(definition);
        _api.Himalayas.Returns(Posting(source: "himalayas", id: "iso-1", company: "Isolate Inc", applyUrl: "https://himalayas.test/jobs/iso-1") with
        {
            DescriptionText = ".NET + Angular.",
            AllowedRegions = [Regions.Latam],
            Mode = WorkMode.Remote,
        });
        RunDetail run = await Client.RunOkAsync(profile.Id);
        RunResultItem item = run.Results.Single();
        PostingLink link = item.Postings.Single();

        ApplicationDetail app = await Client.MarkAsync(new MarkAppliedRequest(run.Run.Id, item.GroupId, link.SourceId, link.ExternalId, null, null)).OkAsync();
        var original = new
        {
            app.Summary.Status,
            app.Summary.LastActivityAt,
            app.Summary.Archived,
            Events = app.Events.Count,
        };

        // 1) Crear análisis → aplicación intacta.
        AgentAnalysisSummary analysis = await Client.CreateAnalysisAsync(new CreateAnalysisRequest(item.GroupId, profile.Id)).AnalysisCreatedAsync();
        await AssertAppUnchangedAsync(app.Summary.Id, original);

        // 2) Pegar resultado inválido → análisis Rejected pero aplicación intacta.
        using HttpResponseMessage paste = await Client.PostAsJsonAsync(
            $"/api/analyses/{analysis.Id}/paste",
            new PasteResultRequest("""{ "templateVersion": "match.v1", "verdict": "Maybe", "strengths": [], "gaps": [], "signals": [] }"""),
            AgentJson.Options,
            Ct);
        paste.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await AssertAppUnchangedAsync(app.Summary.Id, original);

        // 3) Borrar análisis → aplicación intacta.
        using HttpResponseMessage del = await Client.DeleteAsync(new Uri($"/api/analyses/{analysis.Id}", UriKind.Relative), Ct);
        del.StatusCode.Should().Be(HttpStatusCode.NoContent);
        await AssertAppUnchangedAsync(app.Summary.Id, original);
    }

    [Fact]
    public async Task AGT_006_analysis_does_not_change_run_counts_or_scores()
    {
        ProfileDefinition definition = Profile() with
        {
            Name = $"Perfil run-iso {Guid.NewGuid():N}",
            Keywords = [".NET"],
            Sources = ["himalayas"],
            CvLabel = "CV-run-iso",
        };
        ProfileDetail profile = await Client.CreateOkAsync(definition);
        _api.Himalayas.Returns(Posting(source: "himalayas", id: "iso-run-1", company: "RunIso Inc", applyUrl: "https://himalayas.test/jobs/iso-run-1") with
        {
            DescriptionText = ".NET + Angular.",
            AllowedRegions = [Regions.Latam],
            Mode = WorkMode.Remote,
        });
        RunDetail baseline = await Client.RunOkAsync(profile.Id);
        RunSnapshot before = RunSnapshot.From(baseline);

        // 1) Crear análisis.
        AgentAnalysisSummary analysis = await Client.CreateAnalysisAsync(
            new CreateAnalysisRequest(baseline.Results.Single().GroupId, profile.Id)).AnalysisCreatedAsync();
        await AssertRunUnchangedAsync(baseline.Run.Id, before);

        // 2) Pegar resultado inválido → Rejected.
        using (HttpResponseMessage paste = await Client.PostAsJsonAsync(
            $"/api/analyses/{analysis.Id}/paste",
            new PasteResultRequest("""{ "templateVersion": "match.v1", "verdict": "Maybe", "strengths": [], "gaps": [], "signals": [] }"""),
            AgentJson.Options,
            Ct))
        {
            paste.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        }

        await AssertRunUnchangedAsync(baseline.Run.Id, before);

        // 3) Borrar análisis.
        using (HttpResponseMessage del = await Client.DeleteAsync(new Uri($"/api/analyses/{analysis.Id}", UriKind.Relative), Ct))
        {
            del.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        await AssertRunUnchangedAsync(baseline.Run.Id, before);
    }

    private async Task AssertRunUnchangedAsync(Guid runId, RunSnapshot original)
    {
        using HttpResponseMessage response = await Client.GetAsync(new Uri($"/api/runs/{runId}", UriKind.Relative), Ct);
        response.EnsureSuccessStatusCode();
        RunDetail current = (await response.Content.ReadFromJsonAsync<RunDetail>(ProfileJson.Options, Ct))!;
        RunSnapshot.From(current).Should().BeEquivalentTo(original);
    }

    private sealed record RunSnapshot(int Total, int New, int SourceCount, IReadOnlyList<(Guid GroupId, int Score, bool IsNew)> Results)
    {
        public static RunSnapshot From(RunDetail detail) => new(
            detail.Run.Total,
            detail.Run.New,
            detail.Run.Sources.Count,
            [.. detail.Results.Select(r => (r.GroupId, r.Score, r.IsNew))]);
    }

    private async Task AssertAppUnchangedAsync(Guid applicationId, object original)
    {
        using HttpResponseMessage response = await Client.GetAsync(new Uri($"/api/applications/{applicationId}", UriKind.Relative), Ct);
        response.EnsureSuccessStatusCode();
        ApplicationDetail current = (await response.Content.ReadFromJsonAsync<ApplicationDetail>(ProfileJson.Options, Ct))!;
        new
        {
            current.Summary.Status,
            current.Summary.LastActivityAt,
            current.Summary.Archived,
            Events = current.Events.Count,
        }.Should().BeEquivalentTo(original);
    }
}
