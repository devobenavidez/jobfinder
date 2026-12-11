using JobFinder.Modules.AgentBridge;
using JobFinder.Modules.Jobs;
using JobFinder.Modules.Profiles;
using JobFinder.Modules.Profiles.Definition;
using JobFinder.Modules.Tests.Jobs;
using JobFinder.Modules.Tests.Profiles;
using JobFinder.Persistence;
using JobFinder.Persistence.Jobs;
using JobFinder.Sources.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static JobFinder.Modules.Tests.Jobs.JobTestData;

namespace JobFinder.Modules.Tests.AgentBridge;

/// <summary>El prompt es un snapshot autocontenido (AGT-010).</summary>
[Trait("Category", "Integration")]
public sealed class AnalysisSnapshotTests : IClassFixture<JobsApiFixture>
{
    private readonly JobsApiFixture _api;

    public AnalysisSnapshotTests(JobsApiFixture api)
    {
        _api = api;
        _api.Reset();
    }

    private HttpClient Client => _api.Client;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AGT_010_retired_or_closed_posting_does_not_rewrite_inbox()
    {
        ProfileDefinition definition = Profile() with
        {
            Name = $"Perfil snap {Guid.NewGuid():N}",
            Keywords = [".NET"],
            Sources = ["himalayas"],
            CvLabel = "CV-snap",
        };
        ProfileDetail profile = await Client.CreateOkAsync(definition);
        _api.Himalayas.Returns(Posting(source: "himalayas", id: "snap-1", company: "Snap Inc", applyUrl: "https://himalayas.test/jobs/snap-1") with
        {
            DescriptionText = ".NET + Angular.",
            AllowedRegions = [Regions.Latam],
            Mode = WorkMode.Remote,
        });
        RunDetail run = await Client.RunOkAsync(profile.Id);
        Guid groupId = run.Results.Single().GroupId;

        AgentAnalysisSummary analysis = await Client.CreateAnalysisAsync(new CreateAnalysisRequest(groupId, profile.Id)).AnalysisCreatedAsync();
        string promptPath = Path.Combine(_api.AgentInboxDir, $"{analysis.Id:D}.prompt.md");
        string originalContent = await File.ReadAllTextAsync(promptPath, Ct);
        originalContent.Should().NotBeEmpty();

        // La oferta se cierra (JOB-016) y se retira (JOB-011: LastConfirmedAt viejo) después de
        // haber generado el prompt.
        await CloseAndRetirePostingAsync(groupId);

        // Pedir de nuevo con la misma combinación: AGT-005 devuelve el Pendiente existente; AGT-010
        // asegura que el archivo del inbox no se re-escribe con el nuevo estado de la oferta.
        AgentAnalysisSummary again = await Client.CreateAnalysisAsync(new CreateAnalysisRequest(groupId, profile.Id)).AnalysisOkAsync();
        again.Id.Should().Be(analysis.Id);

        string afterContent = await File.ReadAllTextAsync(promptPath, Ct);
        afterContent.Should().Be(originalContent, "el prompt del inbox es snapshot; cambios de estado posteriores no lo reescriben");
    }

    private async Task CloseAndRetirePostingAsync(Guid groupId)
    {
        using IServiceScope scope = _api.Services.CreateScope();
        JobFinderDbContext db = scope.ServiceProvider.GetRequiredService<JobFinderDbContext>();
        TimeProvider clock = scope.ServiceProvider.GetRequiredService<TimeProvider>();
        DateTimeOffset now = clock.GetUtcNow();
        List<StoredPosting> postings = await db.JobPostings.Where(p => p.GroupId == groupId).ToListAsync(Ct);
        foreach (StoredPosting posting in postings)
        {
            posting.ClosedAt = now;
            posting.ClosedBy = ClosureReason.Expired;
            posting.LastConfirmedAt = now.AddDays(-45);
        }

        await db.SaveChangesAsync(Ct);
    }
}
