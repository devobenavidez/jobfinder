using System.Net;
using System.Text;
using JobFinder.Sources.Abstractions;
using JobFinder.Sources.ContractTests.Contract;
using JobFinder.Sources.Himalayas;
using Microsoft.Extensions.Logging;

namespace JobFinder.Sources.ContractTests.Sources;

/// <summary>Decisiones de mapeo de Himalayas que la suite genérica no ve.</summary>
public sealed class HimalayasMappingTests
{
    private const string Nagarro = "https://himalayas.app/companies/nagarro/jobs/staff-engineer-net-fullstack-9758654731";
    private const string LemonIo = "https://himalayas.app/companies/lemon-io/jobs/senior-react-full-stack-developer";
    private const string MindTech = "https://himalayas.app/companies/mindtech/jobs/desarrollador-net-jr-100-remoto";
    private const string Somnio = "https://himalayas.app/companies/somnio-software/jobs/senior-net-developer";

    [Fact]
    public async Task SRC_001_himalayas_unstated_fields_stay_empty_and_stated_ones_map()
    {
        List<JobPosting> postings = await SearchFixtureAsync();

        // Sin montos no hay salario, aunque venga la moneda (lemon.io trae "USD") o el periodo (Somnio, hourly).
        postings.Should().AllSatisfy(p => p.Salary.Should().BeNull());

        JobPosting nagarro = postings.Single(p => p.ExternalId == Nagarro);
        nagarro.AllowedCountries.Should().Equal("CO");
        nagarro.AllowedRegions.Should().BeEmpty("con países listados no está abierta a todo el mundo");
        nagarro.Seniority.Should().Be(Seniority.Senior);
        nagarro.Mode.Should().Be(WorkMode.Remote);
        nagarro.PublishedAt.Should().Be(DateTimeOffset.FromUnixTimeSeconds(1796058639));
        nagarro.ApplyUrl.Should().Be(new Uri(Nagarro + "?utm_source=api"), "los términos exigen applicationLink sin cambios");
        nagarro.DetailUrl.Should().BeNull();
        nagarro.Extra.Should().Contain("employmentType", "Full Time").And.Contain("companySlug", "nagarro").And.NotContainKey("expiresAt");

        postings.Single(p => p.ExternalId == MindTech).Seniority.Should().Be(Seniority.Junior);
        postings.Single(p => p.ExternalId == Somnio).Extra.Should().Contain("employmentType", "Contractor");
    }

    [Fact]
    public async Task SRC_015_himalayas_maps_expiry_date()
    {
        List<JobPosting> postings = await SearchFixtureAsync();

        postings.Single(p => p.ExternalId == Nagarro).ExpiresAt.Should().Be(DateTimeOffset.FromUnixTimeSeconds(1801242639));
        postings.Should().AllSatisfy(p => p.ExpiresAt.Should().NotBeNull("el fixture real trae expiryDate en todas"));
    }

    [Fact]
    public async Task SRC_004_himalayas_country_names_map_to_iso_without_losing_any()
    {
        using var host = new SourceTestHost(new FixtureHandler("himalayas", "ok.json"), null, null, typeof(HimalayasSource).Assembly);

        List<JobPosting> postings = await SourceTestHost.CollectAsync(host.Source<HimalayasSource>(), SourceQuery.Empty, TestContext.Current.CancellationToken);

        // Todos los nombres del fixture real tienen código: ninguno se quitó.
        host.Logs.GetSnapshot().Should().NotContain(r => r.Message.Contains("sin código ISO"));
        postings.Single(p => p.ExternalId == LemonIo).AllowedCountries.Should().HaveCount(76).And.Contain(["KR", "TR", "MD", "US", "CO"]);
        postings.Single(p => p.ExternalId == MindTech).AllowedCountries.Should().HaveCount(56).And.Contain(["CW", "BL", "FK", "VG", "VI", "UM"]);
    }

    [Fact]
    public async Task SRC_001_himalayas_empty_location_restrictions_is_worldwide_and_unknown_names_are_dropped()
    {
        List<JobPosting> postings = await SearchScriptedAsync(
            Job("w-1", locations: "[]"),
            Job("w-2", locations: """["Colombia", "Atlantis"]"""),
            Job("w-3", locations: "null"));

        JobPosting worldwide = postings.Single(p => p.ExternalId == "w-1");
        worldwide.AllowedRegions.Should().Equal(Regions.Worldwide);
        worldwide.AllowedCountries.Should().BeEmpty();

        postings.Single(p => p.ExternalId == "w-2").AllowedCountries.Should().Equal("CO");

        JobPosting unknown = postings.Single(p => p.ExternalId == "w-3");
        unknown.AllowedCountries.Should().BeEmpty();
        unknown.AllowedRegions.Should().BeEmpty("sin el campo no se sabe, no es 'todo el mundo'");
    }

    [Fact]
    public async Task SRC_001_himalayas_unknown_country_name_is_logged()
    {
        using var host = Scripted(Job("w-2", locations: """["Atlantis"]"""));

        await SourceTestHost.CollectAsync(host.Source<HimalayasSource>(), SourceQuery.Empty, TestContext.Current.CancellationToken);

        host.Logs.GetSnapshot().Should().Contain(r => r.Level == LogLevel.Debug && r.Message.Contains("Atlantis"));
    }

    [Fact]
    public async Task SRC_001_himalayas_seniority_maps_only_unambiguous_known_levels()
    {
        List<JobPosting> postings = await SearchScriptedAsync(
            Job("s-1", seniority: """["Mid-level"]"""),
            Job("s-2", seniority: """["Manager"]"""),
            Job("s-3", seniority: """["Director", "Executive"]"""),
            Job("s-4", seniority: """["Senior", "Mid-level"]"""),
            Job("s-5", seniority: """["Senior", "Manager"]"""),
            Job("s-6", seniority: "[]"));

        postings.ToDictionary(p => p.ExternalId, p => p.Seniority).Should().Equal(new Dictionary<string, Seniority?>
        {
            ["s-1"] = Seniority.Mid,
            ["s-2"] = null,
            ["s-3"] = null,
            ["s-4"] = null,
            ["s-5"] = null,
            ["s-6"] = null,
        });
    }

    [Fact]
    public async Task SRC_001_himalayas_salary_keeps_amounts_currency_and_period()
    {
        List<JobPosting> postings = await SearchScriptedAsync(
            Job("p-1", salary: """ "minSalary": 40, "maxSalary": 60, "currency": "USD", "salaryPeriod": "hourly" """),
            Job("p-2", salary: """ "minSalary": 90000, "maxSalary": null, "currency": "EUR", "salaryPeriod": "annual" """),
            Job("p-3", salary: """ "minSalary": 2000, "maxSalary": 3000, "currency": "USD", "salaryPeriod": "weekly" """),
            Job("p-4", salary: """ "minSalary": 5000, "maxSalary": 7000, "currency": "USD", "salaryPeriod": "monthly" """));

        postings.ToDictionary(p => p.ExternalId, p => p.Salary).Should().Equal(new Dictionary<string, SalaryRange?>
        {
            ["p-1"] = new(40, 60, "USD", SalaryPeriod.Hour),
            ["p-2"] = new(90000, null, "EUR", SalaryPeriod.Year),
            ["p-3"] = new(2000, 3000, "USD", SalaryPeriod.Unknown),
            ["p-4"] = new(5000, 7000, "USD", SalaryPeriod.Month),
        });
    }

    [Fact]
    public async Task Himalayas_request_carries_keywords_and_country()
    {
        using var host = new SourceTestHost(new FixtureHandler("himalayas", "empty.json"), null, null, typeof(HimalayasSource).Assembly);
        var query = SourceQuery.Empty with { Keywords = [".net", "angular"], CountryCode = "CO" };

        await SourceTestHost.CollectAsync(host.Source<HimalayasSource>(), query, TestContext.Current.CancellationToken);

        host.Handler.Requests.Should().ContainSingle().Which.RequestUri.Should()
            .Be(new Uri("https://himalayas.app/jobs/api/search?q=.net%20angular&country=CO"));
    }

    private static async Task<List<JobPosting>> SearchFixtureAsync()
    {
        using var host = new SourceTestHost(new FixtureHandler("himalayas", "ok.json"), null, null, typeof(HimalayasSource).Assembly);
        return await SourceTestHost.CollectAsync(host.Source<HimalayasSource>(), SourceQuery.Empty, TestContext.Current.CancellationToken);
    }

    private static async Task<List<JobPosting>> SearchScriptedAsync(params string[] jobs)
    {
        using var host = Scripted(jobs);
        return await SourceTestHost.CollectAsync(host.Source<HimalayasSource>(), SourceQuery.Empty, TestContext.Current.CancellationToken);
    }

    private static SourceTestHost Scripted(params string[] jobs)
    {
        string body = $$"""{ "offset": 0, "limit": 20, "totalCount": {{jobs.Length}}, "jobs": [{{string.Join(',', jobs)}}] }""";
        var handler = new FixtureHandler("himalayas", "empty.json").Then(() => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        });
        return new SourceTestHost(handler, null, null, typeof(HimalayasSource).Assembly);
    }

    /// <summary>Oferta mínima válida con la forma de Himalayas; cada test cambia solo lo que prueba.</summary>
    private static string Job(string id, string locations = """["Colombia"]""", string seniority = "[]",
        string salary = """ "minSalary": null, "maxSalary": null, "currency": null, "salaryPeriod": "annual" """) => $$"""
        {
          "guid": "{{id}}",
          "title": "Developer",
          "companyName": "Acme",
          "applicationLink": "https://himalayas.app/companies/acme/jobs/{{id}}?utm_source=api",
          "description": "<p>Texto</p>",
          "locationRestrictions": {{locations}},
          "seniority": {{seniority}},
          {{salary}},
          "pubDate": 1796058639
        }
        """;
}
