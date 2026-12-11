using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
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

/// <summary>POST /api/analyses: reglas de combinación (AGT-005, AGT-001).</summary>
[Trait("Category", "Integration")]
public sealed class CreateAnalysisTests : IClassFixture<JobsApiFixture>
{
    private readonly JobsApiFixture _api;

    public CreateAnalysisTests(JobsApiFixture api)
    {
        _api = api;
        _api.Reset();
    }

    private HttpClient Client => _api.Client;

    [Fact]
    public async Task AGT_005_one_analysis_per_combination()
    {
        ProfileDetail profile = await CreateProfileAsync();
        Guid groupId = await SetupSingleGroupAsync(profile.Id, "aaa");

        AgentAnalysisSummary first = await Client.CreateAnalysisAsync(new CreateAnalysisRequest(groupId, profile.Id)).AnalysisCreatedAsync();
        AgentAnalysisSummary second = await Client.CreateAnalysisAsync(new CreateAnalysisRequest(groupId, profile.Id)).AnalysisOkAsync();

        second.Id.Should().Be(first.Id, "la misma combinación devuelve el pendiente existente");
        first.Status.Should().Be(AgentAnalysisStatus.Pending);
        first.TemplateVersion.Should().Be("match.v1");
        first.ProfileVersion.Should().Be(1);
        first.PromptSha256.Should().MatchRegex("^[0-9a-f]{64}$");
    }

    [Fact]
    public async Task AGT_005_existing_listo_returns_the_same()
    {
        ProfileDetail profile = await CreateProfileAsync();
        Guid groupId = await SetupSingleGroupAsync(profile.Id, "listo");

        AgentAnalysisSummary first = await Client.CreateAnalysisAsync(new CreateAnalysisRequest(groupId, profile.Id)).AnalysisCreatedAsync();
        // Pegar un resultado válido para pasar la fila a Completed.
        string result = JsonSerializer.Serialize(
            new AgentAnalysisResult("match.v1", MatchVerdict.Strong, ["Sólido en .NET."], [], []),
            AgentJson.Options);
        using (HttpResponseMessage paste = await Client.PostAsJsonAsync(
            $"/api/analyses/{first.Id}/paste",
            new PasteResultRequest(result),
            AgentJson.Options,
            TestContext.Current.CancellationToken))
        {
            paste.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        // Pedir "Analizar" otra vez para la misma combinación: AGT-005 devuelve la fila Completed
        // sin regenerar el prompt ni escribir nada al inbox.
        AgentAnalysisSummary second = await Client.CreateAnalysisAsync(new CreateAnalysisRequest(groupId, profile.Id)).AnalysisOkAsync();

        second.Id.Should().Be(first.Id, "no se crea una nueva fila si ya existe Completed para la combinación");
        second.Status.Should().Be(AgentAnalysisStatus.Completed);
        Directory.GetFiles(_api.AgentInboxDir, "*.prompt.md").Should().BeEmpty("no se vuelve a escribir el prompt al inbox");
    }

    [Fact]
    public async Task AGT_005_pending_request_does_not_duplicate_inbox()
    {
        ProfileDetail profile = await CreateProfileAsync();
        Guid groupId = await SetupSingleGroupAsync(profile.Id, "bbb");

        await Client.CreateAnalysisAsync(new CreateAnalysisRequest(groupId, profile.Id)).AnalysisCreatedAsync();
        await Client.CreateAnalysisAsync(new CreateAnalysisRequest(groupId, profile.Id)).AnalysisOkAsync();

        Directory.GetFiles(_api.AgentInboxDir, "*.prompt.md").Should().HaveCount(1, "AGT-005 no duplica el inbox");
    }

    [Fact]
    public async Task AGT_005_different_profiles_create_different_rows()
    {
        ProfileDetail profileA = await CreateProfileAsync("A");
        ProfileDetail profileB = await CreateProfileAsync("B");
        Guid groupId = await SetupSingleGroupAsync(profileA.Id, "ccc");
        // Que la segunda ejecución con otro perfil no cree un grupo distinto: reusamos el mismo apply URL.
        await SetupExtraRunAsync(profileB.Id);

        AgentAnalysisSummary first = await Client.CreateAnalysisAsync(new CreateAnalysisRequest(groupId, profileA.Id)).AnalysisCreatedAsync();
        AgentAnalysisSummary second = await Client.CreateAnalysisAsync(new CreateAnalysisRequest(groupId, profileB.Id)).AnalysisCreatedAsync();

        second.Id.Should().NotBe(first.Id);
        first.ProfileId.Should().Be(profileA.Id);
        second.ProfileId.Should().Be(profileB.Id);
        Directory.GetFiles(_api.AgentInboxDir, "*.prompt.md").Should().HaveCount(2);
    }

    [Fact]
    public async Task AGT_001_request_from_results_and_applications_match()
    {
        ProfileDetail profile = await CreateProfileAsync();
        Guid groupId = await SetupSingleGroupAsync(profile.Id, "ddd");

        AgentAnalysisSummary fromResults = await Client.CreateAnalysisAsync(new CreateAnalysisRequest(groupId, profile.Id)).AnalysisCreatedAsync();
        // Simular el disparo "desde postulación" borrando la fila (igual que /reanalyze lo haría)
        // y volviendo a crear con el mismo combo: el cuerpo (y su hash) deben coincidir byte a byte.
        await DeleteAnalysisDirectAsync(fromResults.Id);
        AgentAnalysisSummary fromApplications = await Client.CreateAnalysisAsync(new CreateAnalysisRequest(groupId, profile.Id)).AnalysisCreatedAsync();

        fromApplications.PromptSha256.Should().Be(fromResults.PromptSha256, "mismo (grupo, perfil, plantilla) → mismo hash del cuerpo");
    }

    [Fact]
    public async Task create_rejects_unknown_profile()
    {
        using HttpResponseMessage response = await Client.CreateAnalysisAsync(new CreateAnalysisRequest(Guid.NewGuid(), Guid.NewGuid()));

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private async Task<ProfileDetail> CreateProfileAsync(string tag = "x")
    {
        ProfileDefinition definition = Profile() with
        {
            Name = $"Perfil {tag} {Guid.NewGuid():N}",
            Keywords = [".NET"],
            Sources = ["himalayas"],
            CvLabel = $"CV-{tag}",
        };
        return await Client.CreateOkAsync(definition);
    }

    private async Task<Guid> SetupSingleGroupAsync(Guid profileId, string tag)
    {
        _api.Himalayas.Returns(Posting(
            source: "himalayas",
            id: $"{tag}-1",
            title: "Senior .NET Developer",
            company: $"Acme-{tag}",
            applyUrl: $"https://himalayas.test/jobs/{tag}-1") with
        {
            DescriptionText = ".NET + Angular + Azure.",
            AllowedRegions = [Regions.Latam],
            Mode = WorkMode.Remote,
            Salary = new SalaryRange(4000, 6000, "USD", SalaryPeriod.Month),
        });
        RunDetail run = await Client.RunOkAsync(profileId);
        return run.Results.Single().GroupId;
    }

    private async Task SetupExtraRunAsync(Guid profileId)
    {
        // Volver a disparar una ejecución con otro perfil: la oferta ya está guardada; el
        // SearchRun nuevo solo expone el mismo grupo al otro perfil (postings no se vuelven
        // a insertar).
        await Client.RunOkAsync(profileId);
    }

    private async Task DeleteAnalysisDirectAsync(Guid analysisId)
    {
        using IServiceScope scope = _api.Services.CreateScope();
        JobFinderDbContext db = scope.ServiceProvider.GetRequiredService<JobFinderDbContext>();
        AgentAnalysis entity = await db.AgentAnalyses.SingleAsync(a => a.Id == analysisId, TestContext.Current.CancellationToken);
        db.AgentAnalyses.Remove(entity);
        // Borramos también el archivo del inbox para no contar basura en AGT-005 dup test.
        string promptPath = Path.Combine(_api.AgentInboxDir, $"{analysisId:D}.prompt.md");
        if (File.Exists(promptPath))
        {
            File.Delete(promptPath);
        }

        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }
}
