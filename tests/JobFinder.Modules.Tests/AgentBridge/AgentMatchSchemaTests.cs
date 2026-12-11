using System.Text.Json;
using System.Text.Json.Nodes;
using Json.Schema;
using JobFinder.Modules.AgentBridge;

namespace JobFinder.Modules.Tests.AgentBridge;

/// <summary>Esquema de salida del agente generado desde el record (AGT-002).</summary>
public sealed class AgentMatchSchemaTests
{
    private const string SchemaFile = "match.v1.schema.json";

    [Fact]
    public void AGT_002_schema_matches_generated()
    {
        string path = Path.Combine(RepoRoot(), "agent", "schemas", SchemaFile);
        string generated = MatchSchemaExporter.ToText(MatchSchemaExporter.Generate());
        if (Environment.GetEnvironmentVariable("SELROLE_UPDATE_SCHEMAS") == "1")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, generated);
        }

        File.Exists(path).Should().BeTrue($"falta {path}: correr los tests con SELROLE_UPDATE_SCHEMAS=1 lo genera");
        File.ReadAllText(path).ReplaceLineEndings("\n").Should().Be(
            generated,
            "el esquema versionado no coincide con AgentAnalysisResult: regenerarlo con SELROLE_UPDATE_SCHEMAS=1 y revisar si el cambio exige match.v2 (ADR-012)");
    }

    [Fact]
    public void AGT_002_schema_closes_the_vocabularies_from_code()
    {
        JsonObject schema = MatchSchemaExporter.Generate();
        JsonObject properties = schema["properties"]!.AsObject();

        schema["additionalProperties"]!.GetValue<bool>().Should().BeFalse();
        schema["required"]!.AsArray().Select(n => n!.GetValue<string>()).Should().BeEquivalentTo(
            "templateVersion", "verdict", "strengths", "gaps", "signals");
        properties["templateVersion"]!["const"]!.GetValue<string>().Should().Be("match.v1");
        properties["verdict"]!["enum"]!.AsArray().Select(n => n!.GetValue<string>()).Should().BeEquivalentTo(
            "Strong", "Partial", "Weak");
    }

    [Fact]
    public void AGT_002_schema_accepts_a_sample_result_and_rejects_malformed()
    {
        JsonSchema schema = JsonSchema.FromText(MatchSchemaExporter.ToText(MatchSchemaExporter.Generate()));

        var accepted = new AgentAnalysisResult(
            TemplateVersion: "match.v1",
            Verdict: MatchVerdict.Partial,
            Strengths: ["Experiencia sólida en .NET.", "Angular 20+ en producción."],
            Gaps: ["No menciona AWS; la oferta lo pide."],
            Signals: [new MatchSignal("mismatch-seniority", "Pide Staff; perfil es Senior.")]);
        using JsonDocument okJson = JsonDocument.Parse(JsonSerializer.Serialize(accepted, AgentJson.Options));
        schema.Evaluate(okJson.RootElement).IsValid.Should().BeTrue();

        using JsonDocument badVerdict = JsonDocument.Parse("""{ "templateVersion": "match.v1", "verdict": "Maybe", "strengths": [], "gaps": [], "signals": [] }""");
        schema.Evaluate(badVerdict.RootElement).IsValid.Should().BeFalse("Verdict fuera del enum");

        using JsonDocument badVersion = JsonDocument.Parse("""{ "templateVersion": "match.v2", "verdict": "Partial", "strengths": [], "gaps": [], "signals": [] }""");
        schema.Evaluate(badVersion.RootElement).IsValid.Should().BeFalse("templateVersion no coincide con la plantilla");

        using JsonDocument extra = JsonDocument.Parse("""{ "templateVersion": "match.v1", "verdict": "Partial", "strengths": [], "gaps": [], "signals": [], "extra": true }""");
        schema.Evaluate(extra.RootElement).IsValid.Should().BeFalse("additionalProperties: false");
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
