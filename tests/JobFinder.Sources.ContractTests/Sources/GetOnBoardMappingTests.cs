using System.Net;
using System.Text;
using JobFinder.Sources.Abstractions;
using JobFinder.Sources.ContractTests.Contract;
using JobFinder.Sources.GetOnBoard;
using Microsoft.Extensions.Logging;

namespace JobFinder.Sources.ContractTests.Sources;

/// <summary>Decisiones de mapeo de Get on Board que la suite genérica no ve.</summary>
public sealed class GetOnBoardMappingTests
{
    private const string Alluxi = "desarrollador-semi-senior-vue-y-c-net-alluxi-remote-d2a3";
    private const string BcTecnologia = "desarrollador-full-stack-java-net-bc-tecnologia-santiago";
    private const string Niuro = "lead-frontend-engineer-react-net-niuro-remote";
    private const string Devsu = "arquitecto-de-integracion-software-sector-ban-devsu-quito";
    private const string BiceVida = "developer-full-stack-tribu-producto-bice-vida-santiago";

    [Fact]
    public async Task SRC_001_getonbrd_unstated_fields_stay_empty_and_stated_ones_map()
    {
        Dictionary<string, JobPosting> postings = (await SearchFixtureAsync()).ToDictionary(p => p.ExternalId);

        // Remota sin alcance declarado: "Remote" no es un país y no se supone WORLDWIDE.
        JobPosting alluxi = postings[Alluxi];
        alluxi.Mode.Should().Be(WorkMode.Remote);
        alluxi.AllowedCountries.Should().BeEmpty();
        alluxi.AllowedRegions.Should().BeEmpty();
        alluxi.Salary.Should().Be(new SalaryRange(1500, 2500, "USD", SalaryPeriod.Month));
        alluxi.Seniority.Should().Be(Seniority.Mid);
        alluxi.Company.Should().Be("Alluxi");
        alluxi.PublishedAt.Should().Be(DateTimeOffset.FromUnixTimeSeconds(1796053870));
        alluxi.ApplyUrl.Should().Be(new Uri("https://www.getonbrd.com/jobs/" + Alluxi));
        alluxi.DetailUrl.Should().BeNull();
        alluxi.Extra.Should().Contain("remoteModality", "fully_remote").And.Contain("modality", "full_time");

        JobPosting bc = postings[BcTecnologia];
        bc.Mode.Should().Be(WorkMode.Hybrid);
        bc.AllowedCountries.Should().Equal("CL");
        bc.Salary.Should().BeNull("sin montos no hay salario");

        postings[Niuro].Mode.Should().Be(WorkMode.Remote);
        postings[Niuro].Seniority.Should().Be(Seniority.Lead, "expert es el nivel más alto de contribuidor individual");
        postings[Devsu].Mode.Should().Be(WorkMode.Onsite);
        postings[Devsu].AllowedCountries.Should().Equal("EC");
        postings[BiceVida].Seniority.Should().Be(Seniority.Junior);
    }

    [Fact]
    public async Task SRC_015_getonbrd_without_expiry_leaves_it_empty()
    {
        List<JobPosting> postings = await SearchFixtureAsync();

        postings.Should().NotBeEmpty().And.AllSatisfy(p => p.ExpiresAt.Should().BeNull("la API no da vencimiento (SRC-001)"));
    }

    [Fact]
    public async Task SRC_005_getonbrd_description_joins_sections_with_their_headlines()
    {
        JobPosting alluxi = (await SearchFixtureAsync()).Single(p => p.ExternalId == Alluxi);

        string text = alluxi.DescriptionText;
        string[] headlines = ["Funciones principales del rol", "Requisitos y perfil deseado", "Requisitos deseables", "Beneficios y entorno"];
        headlines.Select(h => text.IndexOf(h, StringComparison.Ordinal))
            .Should().AllSatisfy(i => i.Should().BeGreaterThan(0, "el proyecto va primero, sin título"))
            .And.BeInAscendingOrder();
    }

    [Fact]
    public async Task SRC_001_getonbrd_remote_modalities_and_seniorities_map_only_when_stated()
    {
        List<JobPosting> postings = await SearchScriptedAsync(
            Job("t-1", modality: "temporarily_remote", countries: """["Colombia"]""", seniority: "no_experience_required"),
            Job("t-2", modality: "remote_local", countries: """["Remote"]""", seniority: "senior"),
            Job("t-3", modality: null, countries: """["Colombia"]""", seniority: null),
            Job("t-4", modality: "no_remote", countries: """["Atlantis", "Mexico"]""", seniority: "expert"));

        Dictionary<string, JobPosting> byId = postings.ToDictionary(p => p.ExternalId);
        byId["t-1"].Mode.Should().Be(WorkMode.Unknown);
        byId["t-1"].AllowedCountries.Should().Equal("CO");
        byId["t-1"].Seniority.Should().BeNull("sin equivalente en el contrato");
        byId["t-2"].AllowedCountries.Should().BeEmpty();
        byId["t-3"].Mode.Should().Be(WorkMode.Unknown);
        byId["t-3"].AllowedCountries.Should().BeEmpty("sin modalidad no se sabe si el país es oficina o alcance");
        byId["t-3"].Seniority.Should().BeNull();
        byId["t-4"].AllowedCountries.Should().Equal("MX");
    }

    [Fact]
    public async Task SRC_001_getonbrd_unknown_country_name_is_logged()
    {
        using var host = Scripted(Job("t-4", modality: "no_remote", countries: """["Atlantis"]""", seniority: null));

        await SourceTestHost.CollectAsync(host.Source<GetOnBoardSource>(), SourceQuery.Empty, TestContext.Current.CancellationToken);

        host.Logs.GetSnapshot().Should().Contain(r => r.Level == LogLevel.Debug && r.Message.Contains("Atlantis"));
    }

    [Fact]
    public async Task SRC_008_getonbrd_posting_without_expanded_company_is_discarded()
    {
        string withoutCompany = Job("c-1", modality: "hybrid", countries: "[]", seniority: null)
            .Replace("""{ "data": { "id": 1, "type": "company", "attributes": { "name": "Acme" } } }""",
                """{ "data": { "id": 1, "type": "company" } }""", StringComparison.Ordinal);

        List<JobPosting> postings = await SearchScriptedAsync(withoutCompany, Job("c-2", modality: "hybrid", countries: "[]", seniority: null));

        postings.Select(p => p.ExternalId).Should().Equal("c-2");
    }

    [Fact]
    public async Task Getonbrd_request_carries_keywords_language_and_expansions()
    {
        using var host = new SourceTestHost(new FixtureHandler("getonbrd", "empty.json"), null, null, typeof(GetOnBoardSource).Assembly);
        var query = SourceQuery.Empty with { Keywords = [".net", "angular"] };

        await SourceTestHost.CollectAsync(host.Source<GetOnBoardSource>(), query, TestContext.Current.CancellationToken);

        Uri uri = host.Handler.Requests.Should().ContainSingle().Which.RequestUri!;
        uri.GetLeftPart(UriPartial.Path).Should().Be("https://www.getonbrd.com/api/v0/search/jobs");
        Uri.UnescapeDataString(uri.Query).Should().Be("""?query=.net angular&per_page=50&lang=en&expand=["company","seniority","modality"]""");
    }

    private static async Task<List<JobPosting>> SearchFixtureAsync()
    {
        using var host = new SourceTestHost(new FixtureHandler("getonbrd", "ok.json"), null, null, typeof(GetOnBoardSource).Assembly);
        return await SourceTestHost.CollectAsync(host.Source<GetOnBoardSource>(), SourceQuery.Empty, TestContext.Current.CancellationToken);
    }

    private static async Task<List<JobPosting>> SearchScriptedAsync(params string[] jobs)
    {
        using var host = Scripted(jobs);
        return await SourceTestHost.CollectAsync(host.Source<GetOnBoardSource>(), SourceQuery.Empty, TestContext.Current.CancellationToken);
    }

    private static SourceTestHost Scripted(params string[] jobs)
    {
        string body = $$"""{ "data": [{{string.Join(',', jobs)}}], "meta": { "page": 1, "per_page": 50, "total_pages": 1 } }""";
        var handler = new FixtureHandler("getonbrd", "empty.json").Then(() => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        });
        return new SourceTestHost(handler, null, null, typeof(GetOnBoardSource).Assembly);
    }

    /// <summary>Oferta mínima válida con la forma de Get on Board; cada test cambia solo lo que prueba.</summary>
    private static string Job(string id, string? modality, string countries, string? seniority)
    {
        string remote = modality is null ? "null" : $"\"{modality}\"";
        string level = seniority is null
            ? """{ "data": null }"""
            : $$"""{ "data": { "id": "9", "type": "seniority", "attributes": { "name": "x", "locale_key": "{{seniority}}" } } }""";
        return $$"""
            {
              "id": "{{id}}",
              "type": "job",
              "attributes": {
                "title": "Developer",
                "description": "<p>Texto</p>",
                "remote_modality": {{remote}},
                "countries": {{countries}},
                "min_salary": null,
                "max_salary": null,
                "published_at": 1796053870,
                "seniority": {{level}},
                "company": { "data": { "id": 1, "type": "company", "attributes": { "name": "Acme" } } }
              },
              "links": { "public_url": "https://www.getonbrd.com/jobs/{{id}}" }
            }
            """;
    }
}
