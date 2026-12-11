using System.Net.Http.Json;
using JobFinder.Modules.AgentBridge;
using JobFinder.Modules.Jobs;
using JobFinder.Modules.Profiles;
using JobFinder.Modules.Profiles.Definition;
using JobFinder.Modules.Tests.Jobs;
using JobFinder.Modules.Tests.Profiles;
using JobFinder.Persistence;
using JobFinder.Persistence.AgentBridge;
using JobFinder.Sources.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static JobFinder.Modules.Tests.Jobs.JobTestData;

namespace JobFinder.Modules.Tests.AgentBridge;

/// <summary>
/// Coexistencia histórica por versión de plantilla (AGT-004). Un análisis guardado conserva su
/// <c>template_version</c> aunque la plantilla vigente suba; la clave única
/// <c>(group_id, profile_id, profile_version, template_version)</c> deja convivir dos filas con
/// la misma combinación de grupo+perfil pero plantilla distinta.
/// </summary>
[Trait("Category", "Integration")]
public sealed class AnalysisVersioningTests : IClassFixture<JobsApiFixture>
{
    private readonly JobsApiFixture _api;

    public AnalysisVersioningTests(JobsApiFixture api)
    {
        _api = api;
        _api.Reset();
    }

    private HttpClient Client => _api.Client;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AGT_004_old_analyses_keep_their_template_version()
    {
        Context context = await SetupAsync("v1keep");
        // Simulamos un análisis guardado hace tiempo con una plantilla ya no vigente (match.v0).
        Guid oldId = await InsertAnalysisAsync(context.GroupId, context.ProfileId, context.ProfileVersion, templateVersion: "match.v0");

        using HttpResponseMessage response = await Client.GetAsync(new Uri($"/api/analyses/{oldId}", UriKind.Relative), Ct);
        response.EnsureSuccessStatusCode();
        AgentAnalysisDetail detail = (await response.Content.ReadFromJsonAsync<AgentAnalysisDetail>(AgentJson.Options, Ct))!;

        detail.Summary.TemplateVersion.Should().Be("match.v0", "la versión del análisis no se reinterpreta");
    }

    [Fact]
    public async Task AGT_004_both_versions_coexist_after_bump()
    {
        Context context = await SetupAsync("v1coexist");
        // Fila vieja con match.v0 ya guardada.
        Guid oldId = await InsertAnalysisAsync(context.GroupId, context.ProfileId, context.ProfileVersion, templateVersion: "match.v0");

        // Pedir uno nuevo: sale con match.v1 (la vigente) y no conflicta con la vieja.
        AgentAnalysisSummary fresh = await Client.CreateAnalysisAsync(new CreateAnalysisRequest(context.GroupId, context.ProfileId)).AnalysisCreatedAsync();
        fresh.TemplateVersion.Should().Be("match.v1");

        using HttpResponseMessage list = await Client.GetAsync(new Uri($"/api/analyses?groupId={context.GroupId}", UriKind.Relative), Ct);
        list.EnsureSuccessStatusCode();
        List<AgentAnalysisSummary> rows = (await list.Content.ReadFromJsonAsync<List<AgentAnalysisSummary>>(AgentJson.Options, Ct))!;

        rows.Should().HaveCount(2);
        rows.Select(r => r.TemplateVersion).Should().BeEquivalentTo(["match.v0", "match.v1"]);
        rows.Should().Contain(r => r.Id == oldId, "el análisis viejo con plantilla retirada sigue existiendo");
        rows.Should().Contain(r => r.Id == fresh.Id, "coexiste con el nuevo de la plantilla vigente");
    }

    private async Task<Context> SetupAsync(string tag)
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
            company: $"Ver-{tag}",
            applyUrl: $"https://himalayas.test/jobs/{tag}-1") with
        {
            DescriptionText = ".NET + Angular.",
            AllowedRegions = [Regions.Latam],
            Mode = WorkMode.Remote,
        });
        RunDetail run = await Client.RunOkAsync(profile.Id);
        RunResultItem item = run.Results.Single();
        return new Context(item.GroupId, profile.Id, run.Run.ProfileVersion);
    }

    private async Task<Guid> InsertAnalysisAsync(Guid groupId, Guid profileId, int profileVersion, string templateVersion)
    {
        using IServiceScope scope = _api.Services.CreateScope();
        JobFinderDbContext db = scope.ServiceProvider.GetRequiredService<JobFinderDbContext>();
        TimeProvider clock = scope.ServiceProvider.GetRequiredService<TimeProvider>();
        DateTimeOffset now = clock.GetUtcNow();
        Guid id = Guid.CreateVersion7(now);
        db.AgentAnalyses.Add(new AgentAnalysis
        {
            Id = id,
            GroupId = groupId,
            ProfileId = profileId,
            ProfileVersion = profileVersion,
            TemplateVersion = templateVersion,
            PromptSha256 = new string('a', 64),
            Status = AgentAnalysisStatus.Completed,
            ResultJson = """{"templateVersion":"match.v0","verdict":"Strong","strengths":[],"gaps":[],"signals":[]}""",
            RequestedAt = now.AddDays(-30),
            CompletedAt = now.AddDays(-30),
        });
        await db.SaveChangesAsync(Ct);
        return id;
    }

    private sealed record Context(Guid GroupId, Guid ProfileId, int ProfileVersion);
}
