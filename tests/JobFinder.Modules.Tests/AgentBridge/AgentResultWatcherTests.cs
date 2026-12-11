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

/// <summary>Procesado automático del outbox por el watcher (AGT-003, AGT-007, AGT-008).</summary>
[Trait("Category", "Integration")]
public sealed class AgentResultWatcherTests : IClassFixture<JobsApiFixture>
{
    private readonly JobsApiFixture _api;

    public AgentResultWatcherTests(JobsApiFixture api)
    {
        _api = api;
        _api.Reset();
    }

    private HttpClient Client => _api.Client;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AGT_007_done_file_triggers_processing()
    {
        AgentAnalysisSummary analysis = await CreatePendingAsync("w1");
        await WriteResultAndDoneAsync(analysis.Id, Valid());

        await SweepAsync();

        (await LoadAsync(analysis.Id)).Status.Should().Be(AgentAnalysisStatus.Completed);
    }

    [Fact]
    public async Task AGT_007_result_without_done_is_ignored()
    {
        AgentAnalysisSummary analysis = await CreatePendingAsync("w2");
        // Solo el .result.json; falta el .done.
        string id = analysis.Id.ToString("D");
        await File.WriteAllTextAsync(Path.Combine(_api.AgentOutboxDir, id + ".result.json"), JsonSerializer.Serialize(Valid(), AgentJson.Options), Ct);

        await SweepAsync();

        (await LoadAsync(analysis.Id)).Status.Should().Be(AgentAnalysisStatus.Pending);
    }

    [Fact]
    public async Task AGT_007_startup_sweep_processes_pending_dones()
    {
        AgentAnalysisSummary analysis = await CreatePendingAsync("w3");
        // Simulamos que Selrole estaba apagado cuando el agente terminó: el watcher no estaba vivo.
        await WriteResultAndDoneAsync(analysis.Id, Valid());

        // El barrido del arranque hace lo mismo: invocar SweepAsync.
        await SweepAsync();

        (await LoadAsync(analysis.Id)).Status.Should().Be(AgentAnalysisStatus.Completed);
    }

    [Fact]
    public async Task AGT_008_success_moves_inbox_result_and_done_to_archive_by_month()
    {
        AgentAnalysisSummary analysis = await CreatePendingAsync("w4");
        await WriteResultAndDoneAsync(analysis.Id, Valid());

        await SweepAsync();

        string id = analysis.Id.ToString("D");
        Directory.GetFiles(_api.AgentInboxDir, $"{id}.prompt.md").Should().BeEmpty();
        Directory.GetFiles(_api.AgentOutboxDir, $"{id}.*").Should().BeEmpty();
        Directory.EnumerateFiles(Path.Combine(_api.AgentRoot, "archive"), $"{id}.prompt.md", SearchOption.AllDirectories).Should().ContainSingle();
        Directory.EnumerateFiles(Path.Combine(_api.AgentRoot, "archive"), $"{id}.result.json", SearchOption.AllDirectories).Should().ContainSingle();
        Directory.EnumerateFiles(Path.Combine(_api.AgentRoot, "archive"), $"{id}.done", SearchOption.AllDirectories).Should().ContainSingle();
    }

    [Fact]
    public async Task AGT_003_rejected_result_is_moved_with_error_file()
    {
        AgentAnalysisSummary analysis = await CreatePendingAsync("w5");
        string invalid = """{ "templateVersion": "match.v1", "verdict": "Maybe", "strengths": [], "gaps": [], "signals": [] }""";
        string id = analysis.Id.ToString("D");
        await File.WriteAllTextAsync(Path.Combine(_api.AgentOutboxDir, id + ".result.json"), invalid, Ct);
        await File.WriteAllTextAsync(Path.Combine(_api.AgentOutboxDir, id + ".done"), string.Empty, Ct);

        await SweepAsync();

        AgentAnalysis saved = await LoadAsync(analysis.Id);
        saved.Status.Should().Be(AgentAnalysisStatus.Rejected);
        saved.RejectedReason.Should().NotBeNullOrWhiteSpace();
        Directory.EnumerateFiles(Path.Combine(_api.AgentRoot, "rejected"), $"{id}.error.txt", SearchOption.AllDirectories).Should().ContainSingle();
        Directory.EnumerateFiles(Path.Combine(_api.AgentRoot, "rejected"), $"{id}.result.json", SearchOption.AllDirectories).Should().ContainSingle();
    }

    [Fact]
    public async Task AGT_008_partial_move_leaves_row_listo()
    {
        AgentAnalysisSummary analysis = await CreatePendingAsync("w8partial");
        await WriteResultAndDoneAsync(analysis.Id, Valid());

        string id = analysis.Id.ToString("D");
        string resultPath = Path.Combine(_api.AgentOutboxDir, id + ".result.json");

        // Mantenemos abierto el .result.json con un FileShare restrictivo: la lectura inicial
        // dentro de ProcessDoneAsync usa FileShare.Read por defecto → sigue funcionando; el move
        // posterior falla con IOException (archivo en uso) y AgentFileMoves lo traga como
        // best-effort. Invariante crítica de AGT-008: la fila igual queda Completed con el jsonb
        // persistido; no hay rollback que pierda el resultado del agente.
        using FileStream hold = new(resultPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        await SweepAsync();

        AgentAnalysis saved = await LoadAsync(analysis.Id);
        saved.Status.Should().Be(AgentAnalysisStatus.Completed, "la fila queda Listo aunque el move fallara");
        saved.ResultJson.Should().NotBeNullOrEmpty("el jsonb se persistió antes del move; el fallo no lo deshace");
    }

    [Fact]
    public async Task AGT_009_cancel_racing_done_moves_everything_to_deleted()
    {
        AgentAnalysisSummary analysis = await CreatePendingAsync("w6");
        // El usuario cancela antes de que el agente termine.
        using HttpResponseMessage del = await Client.DeleteAsync(new Uri($"/api/analyses/{analysis.Id}", UriKind.Relative), Ct);
        del.EnsureSuccessStatusCode();

        // El agente llega tarde con su resultado y .done.
        await WriteResultAndDoneAsync(analysis.Id, Valid());

        await SweepAsync();

        string id = analysis.Id.ToString("D");
        Directory.GetFiles(_api.AgentOutboxDir, $"{id}.*").Should().BeEmpty("el archivo huérfano se mueve a archive/deleted");
        Directory.EnumerateFiles(_api.AgentDeletedDir, $"{id}.result.json", SearchOption.AllDirectories).Should().ContainSingle();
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
            company: $"Watcher-{tag}",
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

    private async Task WriteResultAndDoneAsync(Guid analysisId, AgentAnalysisResult payload)
    {
        string id = analysisId.ToString("D");
        await File.WriteAllTextAsync(
            Path.Combine(_api.AgentOutboxDir, id + ".result.json"),
            JsonSerializer.Serialize(payload, AgentJson.Options),
            Ct);
        await File.WriteAllTextAsync(Path.Combine(_api.AgentOutboxDir, id + ".done"), string.Empty, Ct);
    }

    private async Task SweepAsync()
    {
        using IServiceScope scope = _api.Services.CreateScope();
        AgentResultProcessor processor = scope.ServiceProvider.GetRequiredService<AgentResultProcessor>();
        await processor.SweepAsync(Ct);
    }

    private async Task<AgentAnalysis> LoadAsync(Guid id)
    {
        using IServiceScope scope = _api.Services.CreateScope();
        JobFinderDbContext db = scope.ServiceProvider.GetRequiredService<JobFinderDbContext>();
        return await db.AgentAnalyses.AsNoTracking().SingleAsync(a => a.Id == id, Ct);
    }

    private static AgentAnalysisResult Valid() => new(
        TemplateVersion: "match.v1",
        Verdict: MatchVerdict.Strong,
        Strengths: ["Sólido en .NET."],
        Gaps: [],
        Signals: []);
}
