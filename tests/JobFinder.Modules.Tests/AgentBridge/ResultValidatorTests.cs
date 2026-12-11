using System.Text.Json;
using JobFinder.Modules.AgentBridge;

namespace JobFinder.Modules.Tests.AgentBridge;

/// <summary>Rechazo del <c>.result.json</c> del agente contra el esquema (AGT-002, AGT-003).</summary>
public sealed class ResultValidatorTests
{
    private static ResultValidator CreateValidator()
    {
        string schemaPath = Path.Combine(RepoRoot(), "agent", "schemas", "match.v1.schema.json");
        return new ResultValidator(schemaPath);
    }

    [Fact]
    public void AGT_002_backend_rejects_what_schema_rejects()
    {
        ResultValidator validator = CreateValidator();
        string[] rejected =
        [
            // Enum fuera de valores.
            """{ "templateVersion": "match.v1", "verdict": "Maybe", "strengths": [], "gaps": [], "signals": [] }""",
            // templateVersion incorrecta (const).
            """{ "templateVersion": "match.v2", "verdict": "Partial", "strengths": [], "gaps": [], "signals": [] }""",
            // additionalProperties: false.
            """{ "templateVersion": "match.v1", "verdict": "Partial", "strengths": [], "gaps": [], "signals": [], "other": 1 }""",
            // signals[].type no es kebab-case.
            """{ "templateVersion": "match.v1", "verdict": "Partial", "strengths": [], "gaps": [], "signals": [ { "type": "Green Flag", "message": "ok" } ] }""",
            // strengths excede el tope.
            $$"""{ "templateVersion": "match.v1", "verdict": "Partial", "strengths": {{TooManyStrengths()}}, "gaps": [], "signals": [] }""",
        ];

        foreach (string sample in rejected)
        {
            ResultValidation result = validator.Validate(sample);
            result.IsValid.Should().BeFalse($"el esquema debería rechazar: {sample[..Math.Min(80, sample.Length)]}");
            result.Reason.Should().NotBeNullOrWhiteSpace();
            result.Result.Should().BeNull();
            result.NormalizedJson.Should().BeNull();
        }
    }

    [Fact]
    public void AGT_003_invalid_result_is_rejected_with_reason()
    {
        ResultValidator validator = CreateValidator();

        ResultValidation empty = validator.Validate(string.Empty);
        empty.IsValid.Should().BeFalse();
        empty.Reason.Should().Contain("vacío");

        ResultValidation malformed = validator.Validate("{ this is not json");
        malformed.IsValid.Should().BeFalse();
        malformed.Reason.Should().Contain("no es JSON válido");

        ResultValidation missing = validator.Validate("""{ "verdict": "Partial" }""");
        missing.IsValid.Should().BeFalse();
        missing.Reason.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public void AGT_002_valid_result_yields_normalized_json_and_record()
    {
        ResultValidator validator = CreateValidator();
        string raw = JsonSerializer.Serialize(
            new AgentAnalysisResult(
                TemplateVersion: "match.v1",
                Verdict: MatchVerdict.Partial,
                Strengths: ["Senior .NET.", "Angular 20+."],
                Gaps: ["Sin AWS."],
                Signals: [new MatchSignal("mismatch-seniority", "Pide Staff; perfil es Senior.")]),
            AgentJson.Options);

        ResultValidation result = validator.Validate(raw);

        result.IsValid.Should().BeTrue(result.Reason);
        result.Result.Should().NotBeNull();
        result.Result!.Verdict.Should().Be(MatchVerdict.Partial);
        result.Result!.Signals.Should().ContainSingle().Which.Type.Should().Be("mismatch-seniority");
        result.NormalizedJson.Should().NotBeNullOrWhiteSpace();
        JsonDocument.Parse(result.NormalizedJson!).RootElement.GetProperty("verdict").GetString().Should().Be("Partial");
    }

    private static string TooManyStrengths()
    {
        IEnumerable<string> many = Enumerable.Range(1, 11).Select(i => $"\"punto {i}\"");
        return "[" + string.Join(", ", many) + "]";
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
