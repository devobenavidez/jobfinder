using JobFinder.Modules.AgentBridge;
using JobFinder.Modules.Profiles.Definition;
using JobFinder.Modules.Tests.Profiles;
using JobFinder.Sources.Abstractions;

namespace JobFinder.Modules.Tests.AgentBridge;

/// <summary>Determinismo del prompt y snapshot autocontenido (AGT-001, AGT-010).</summary>
public sealed class PromptBuilderTests
{
    private static readonly Guid FixedAnalysisId = new("11111111-1111-7111-8111-111111111111");
    private static readonly Guid FixedGroupId = new("22222222-2222-7222-8222-222222222222");

    [Fact]
    public void AGT_001_same_input_produces_same_prompt_and_hash()
    {
        var builder = CreateBuilder(out AgentPaths paths);
        AgentRequest request = SampleRequest();

        BuiltPrompt first = builder.Build(request);
        BuiltPrompt second = builder.Build(request);

        first.Body.Should().Be(second.Body);
        first.BodySha256.Should().Be(second.BodySha256);
        first.PromptText.Should().Be(second.PromptText);
        first.BodySha256.Should().MatchRegex("^[0-9a-f]{64}$");
    }

    [Fact]
    public void AGT_001_request_from_results_and_applications_match()
    {
        var builder = CreateBuilder(out _);
        AgentRequest fromResults = SampleRequest() with { AnalysisId = new("aaaaaaaa-aaaa-7aaa-8aaa-aaaaaaaaaaaa") };
        AgentRequest fromApplications = SampleRequest() with { AnalysisId = new("bbbbbbbb-bbbb-7bbb-8bbb-bbbbbbbbbbbb") };

        BuiltPrompt a = builder.Build(fromResults);
        BuiltPrompt b = builder.Build(fromApplications);

        a.Body.Should().Be(b.Body, "el cuerpo solo depende de (grupo, perfil-versión, plantilla)");
        a.BodySha256.Should().Be(b.BodySha256);
        a.PromptText.Should().NotBe(b.PromptText, "la cabecera lleva los paths con el id del análisis");
    }

    [Fact]
    public void AGT_001_prompt_contains_absolute_paths()
    {
        var builder = CreateBuilder(out AgentPaths paths);
        AgentRequest request = SampleRequest();

        BuiltPrompt built = builder.Build(request);

        built.PromptText.Should().Contain(paths.SchemaPath);
        built.PromptText.Should().Contain(built.ResultPath);
        built.PromptText.Should().Contain(built.DonePath);
        built.PromptText.Should().Contain("crea el archivo vacío", "la cabecera pide crear el .done al terminar");
        Path.IsPathFullyQualified(built.ResultPath).Should().BeTrue();
        Path.IsPathFullyQualified(built.DonePath).Should().BeTrue();
    }

    [Fact]
    public void AGT_001_source_and_field_order_is_stable()
    {
        var builder = CreateBuilder(out _);
        AgentRequest ordered = SampleRequest();
        AgentRequest reordered = ordered with
        {
            Sources = [.. ordered.Sources.Reverse()],
            Profile = ordered.Profile with
            {
                Keywords = [.. ordered.Profile.Keywords.Reverse()],
                Languages = [.. ordered.Profile.Languages.Reverse()],
                AcceptedRegions = [.. ordered.Profile.AcceptedRegions.Reverse()],
            },
        };

        BuiltPrompt a = builder.Build(ordered);
        BuiltPrompt b = builder.Build(reordered);

        a.Body.Should().Be(b.Body);
        a.BodySha256.Should().Be(b.BodySha256);
    }

    [Fact]
    public void AGT_010_prompt_is_self_contained()
    {
        var builder = CreateBuilder(out _);
        AgentRequest request = SampleRequest();

        BuiltPrompt built = builder.Build(request);

        foreach (JobPosting posting in request.Sources)
        {
            built.Body.Should().Contain(posting.SourceId);
            built.Body.Should().Contain(posting.Title);
            built.Body.Should().Contain(posting.Company);
            built.Body.Should().Contain(posting.DescriptionText.Trim());
            built.Body.Should().Contain(posting.ApplyUrl.ToString());
        }

        built.Body.Should().Contain(request.Profile.Name);
        built.Body.Should().Contain(request.Profile.ResidenceCountry);
        built.Body.Should().Contain("## Esquema de salida");
        built.Body.Should().Contain("\"match.v1\"");
    }

    private static PromptBuilder CreateBuilder(out AgentPaths paths)
    {
        string repoRoot = RepoRoot();
        paths = new AgentPaths(
            InboxDir: Path.Combine(repoRoot, "agent", "inbox"),
            OutboxDir: Path.Combine(repoRoot, "agent", "outbox"),
            SchemaPath: Path.Combine(repoRoot, "agent", "schemas", "match.v1.schema.json"),
            TemplatePath: Path.Combine(repoRoot, "agent", "templates", "match.v1.md"));
        return new PromptBuilder(paths);
    }

    private static AgentRequest SampleRequest()
    {
        ProfileDefinition profile = ProfileTestData.Valid();
        JobPosting himalayas = new(
            SourceId: "himalayas",
            ExternalId: "H-1",
            Title: "Senior .NET Engineer",
            Company: "Acme Corp",
            ApplyUrl: new Uri("https://acme.example.com/apply/1"),
            DetailUrl: new Uri("https://himalayas.app/jobs/1"),
            DescriptionText: "Trabajo .NET + Postgres + AWS. Buscamos Senior con 5+ años.",
            Mode: WorkMode.Remote,
            AllowedCountries: ["CO", "MX", "AR"],
            AllowedRegions: [Regions.Latam],
            Salary: new SalaryRange(80000m, 100000m, "USD", SalaryPeriod.Year),
            Seniority: Seniority.Senior,
            PublishedAt: new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero),
            Extra: new Dictionary<string, string> { ["category"] = "backend" },
            ExpiresAt: null);
        JobPosting remotive = new(
            SourceId: "remotive",
            ExternalId: "R-42",
            Title: "Senior .NET Backend",
            Company: "Acme Corp.",
            ApplyUrl: new Uri("https://acme.example.com/apply/1"),
            DetailUrl: new Uri("https://remotive.com/remote-jobs/42"),
            DescriptionText: "Mismo puesto publicado en Remotive.",
            Mode: WorkMode.Remote,
            AllowedCountries: ["CO", "MX"],
            AllowedRegions: [Regions.Latam, Regions.Worldwide],
            Salary: null,
            Seniority: Seniority.Senior,
            PublishedAt: new DateTimeOffset(2026, 12, 2, 0, 0, 0, TimeSpan.Zero),
            Extra: new Dictionary<string, string>(),
            ExpiresAt: null);
        return new AgentRequest(FixedAnalysisId, FixedGroupId, profile, ProfileVersion: 3, Sources: [himalayas, remotive]);
    }

    private static string RepoRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "JobFinder.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("No se encontró la raíz del repo (JobFinder.slnx).");
    }
}
