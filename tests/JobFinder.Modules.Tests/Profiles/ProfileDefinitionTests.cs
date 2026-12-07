using System.Text.Json;
using System.Text.Json.Nodes;
using FluentValidation.Results;
using Json.Schema;
using JobFinder.Modules.Profiles.Definition;
using JobFinder.Sources.Abstractions;

namespace JobFinder.Modules.Tests.Profiles;

/// <summary>Reglas de la definición del perfil sin base de datos (PRF-001, PRF-002, PRF-008).</summary>
public sealed class ProfileDefinitionTests
{
    private const string SchemaFile = "profile.v1.schema.json";

    [Fact]
    public void PRF_001_profile_requires_name_keyword_or_title_term_and_residence_country()
    {
        Errors(ProfileTestData.Valid()).Should().BeEmpty();
        Errors(ProfileTestData.Valid() with { Keywords = [], TitleTerms = ["Architect"] }).Should().BeEmpty("basta un término de título");

        Dictionary<string, string[]> errors = Errors(new ProfileDefinition { Name = "  ", Keywords = [" "], ResidenceCountry = "" });

        errors.Should().ContainKeys("name", "keywords", "residenceCountry");
        errors["keywords"].Should().ContainSingle().Which.Should().Contain("palabra clave o un término de título");
    }

    [Fact]
    public void PRF_002_closed_values_are_validated()
    {
        Dictionary<string, string[]> errors = Errors(ProfileTestData.Valid() with
        {
            ResidenceCountry = "XX",
            AcceptedRegions = ["MARS"],
            WorkModes = [WorkMode.Unknown],
            Seniorities = [(Seniority)42],
            Languages = ["spa"],
            Sources = ["linkedin"],
            PublishedWithinDays = 0,
            StaleAfterDays = 0,
        });

        errors.Keys.Should().BeEquivalentTo(
            "residenceCountry", "acceptedRegions[0]", "workModes[0]", "seniorities[0]", "languages[0]", "sources[0]",
            "publishedWithinDays", "staleAfterDays");
        errors["sources[0]"].Single().Should().Contain("linkedin");
    }

    [Fact]
    public void PRF_002_min_salary_requires_positive_amount_and_currency()
    {
        Dictionary<string, string[]> errors = Errors(ProfileTestData.Valid() with
        {
            MinSalary = new MinSalary { Amount = 0, Currency = "", Period = SalaryPeriod.Unknown },
        });

        errors.Keys.Should().BeEquivalentTo("minSalary.amount", "minSalary.currency", "minSalary.period");
        Errors(ProfileTestData.Valid() with { MinSalary = null }).Should().BeEmpty("sin salario mínimo no se filtra");
    }

    [Fact]
    public void PRF_002_stale_after_days_defaults_to_21()
    {
        ProfileDefinition parsed = JsonSerializer.Deserialize<ProfileDefinition>(
            """{ "name": "Angular", "keywords": ["angular"], "residenceCountry": "co" }""", ProfileJson.Options)!;

        ProfileDefinition normalized = ProfileDefinitions.Normalize(parsed);

        normalized.StaleAfterDays.Should().Be(21);
        normalized.SchemaVersion.Should().Be(1);
        normalized.ResidenceCountry.Should().Be("CO");
        Errors(parsed).Should().BeEmpty();
    }

    [Fact]
    public void PRF_008_committed_schema_matches_definition()
    {
        string path = Path.Combine(RepoRoot(), "agent", "schemas", SchemaFile);
        string generated = ProfileSchema.ToText(ProfileSchema.Generate());
        if (Environment.GetEnvironmentVariable("SELROLE_UPDATE_SCHEMAS") == "1")
        {
            File.WriteAllText(path, generated);
        }

        File.Exists(path).Should().BeTrue($"falta {path}: correr los tests con SELROLE_UPDATE_SCHEMAS=1 lo genera");
        File.ReadAllText(path).ReplaceLineEndings("\n").Should().Be(
            generated, "el esquema versionado no coincide con ProfileDefinition: regenerarlo con SELROLE_UPDATE_SCHEMAS=1 y revisar si el cambio exige v2 (ADR-008)");
    }

    [Fact]
    public void PRF_008_accepted_definitions_validate_against_the_schema()
    {
        JsonSchema schema = JsonSchema.FromText(ProfileSchema.ToText(ProfileSchema.Generate()));
        ProfileDefinition[] accepted =
        [
            ProfileTestData.Valid(),
            new ProfileDefinition { Name = "Mínimo", TitleTerms = ["Architect"], ResidenceCountry = "CO" },
        ];

        accepted.Should().AllSatisfy(definition =>
        {
            ProfileDefinition normalized = ProfileDefinitions.Normalize(definition);
            Errors(normalized).Should().BeEmpty();
            using JsonDocument json = JsonDocument.Parse(ProfileDefinitions.ToJson(normalized));
            schema.Evaluate(json.RootElement).IsValid.Should().BeTrue();
        });
    }

    [Fact]
    public void PRF_008_schema_closes_the_vocabularies_from_code()
    {
        JsonObject schema = ProfileSchema.Generate();
        JsonObject properties = schema["properties"]!.AsObject();

        schema["required"]!.AsArray().Select(n => n!.GetValue<string>()).Should().BeEquivalentTo("schemaVersion", "name", "residenceCountry");
        Values(properties["residenceCountry"]!["enum"]).Should().HaveCount(CountryCodes.All.Count).And.Contain("CO");
        Values(properties["acceptedRegions"]!["items"]!["enum"]).Should().BeEquivalentTo(Regions.All);
        Values(properties["workModes"]!["items"]!["enum"]).Should().BeEquivalentTo("Remote", "Hybrid", "Onsite");
        properties["schemaVersion"]!["const"]!.GetValue<int>().Should().Be(1);
        properties["minSalary"]!["required"]!.AsArray().Select(n => n!.GetValue<string>()).Should().BeEquivalentTo("amount", "currency", "period");
        properties["minSalary"]!["additionalProperties"]!.GetValue<bool>().Should().BeFalse();
    }

    [Fact]
    public void PRF_008_invalid_definition_is_rejected_with_field_and_reason()
    {
        Dictionary<string, string[]> errors = Errors(ProfileTestData.Valid() with { SchemaVersion = 2, ResidenceCountry = "Colombia" });

        errors["schemaVersion"].Single().Should().Contain("versión de esquema");
        errors["residenceCountry"].Single().Should().Contain("ISO 3166-1");
    }

    [Fact]
    public void PRF_003_normalization_makes_equivalent_definitions_equal()
    {
        ProfileDefinition a = ProfileTestData.Valid();
        ProfileDefinition b = a with
        {
            Name = "  .NET backend remoto ",
            ResidenceCountry = "co",
            AcceptedRegions = [Regions.Worldwide, Regions.Latam, Regions.Latam],
            Keywords = [".net", " c# ", ".NET"], // sin repetidos ni espacios; las mayúsculas del usuario se conservan
        };

        ProfileDefinitions.AreEqual(ProfileDefinitions.Normalize(a), ProfileDefinitions.Normalize(b)).Should().BeTrue();
        ProfileDefinitions.ChangedFields(ProfileDefinitions.Normalize(a), ProfileDefinitions.Normalize(a with { StaleAfterDays = 30, Keywords = ["go"] }))
            .Should().BeEquivalentTo("keywords", "staleAfterDays");
    }

    private static Dictionary<string, string[]> Errors(ProfileDefinition definition)
    {
        ValidationResult result = ProfileTestData.Validator().Validate(ProfileDefinitions.Normalize(definition));
        return ProfileValidation.Errors(result);
    }

    private static IEnumerable<string> Values(JsonNode? array) => array!.AsArray().Select(n => n!.GetValue<string>());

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
