using System.Net;
using System.Text;
using JobFinder.Sources.Abstractions;
using JobFinder.Sources.ContractTests.Contract;
using JobFinder.Sources.Jobicy;
using Microsoft.Extensions.Logging;

namespace JobFinder.Sources.ContractTests.Sources;

/// <summary>Decisiones de mapeo de Jobicy que la suite genérica no ve.</summary>
public sealed class JobicyMappingTests
{
    [Fact]
    public async Task SRC_015_jobicy_maps_expiry_date()
    {
        using var host = new SourceTestHost(new FixtureHandler("jobicy", "ok.json"), null, null, typeof(JobicySource).Assembly);
        List<JobPosting> postings = await SourceTestHost.CollectAsync(host.Source<JobicySource>(), SourceQuery.Empty, TestContext.Current.CancellationToken);

        postings.Single(p => p.ExternalId == "165500").ExpiresAt.Should().Be(new DateTimeOffset(2027, 1, 1, 23, 59, 59, TimeSpan.Zero));
        postings.Should().AllSatisfy(p => p.ExpiresAt.Should().NotBeNull("el fixture real trae expiryDate en todas"));
    }

    [Fact]
    public async Task SRC_001_jobicy_unstated_fields_stay_empty_and_stated_ones_map()
    {
        Dictionary<string, JobPosting> postings = (await SearchFixtureAsync()).ToDictionary(p => p.ExternalId);

        JobPosting fluxon = postings["167627"];
        fluxon.Salary.Should().BeNull("Jobicy omite el salario cuando no lo hay");
        fluxon.Seniority.Should().Be(Seniority.Senior);
        fluxon.AllowedCountries.Should().Equal("AR");
        fluxon.AllowedRegions.Should().BeEmpty();
        fluxon.Mode.Should().Be(WorkMode.Remote);

        JobPosting gofasti = postings["165500"];
        gofasti.Seniority.Should().BeNull("jobLevel 'Any' llega sin niveles");
        gofasti.Salary.Should().Be(new SalaryRange(2000, 2300, "USD", SalaryPeriod.Month));
        gofasti.AllowedCountries.Should().Equal("MX");
        gofasti.PublishedAt.Should().Be(new DateTimeOffset(2026, 12, 2, 14, 17, 22, TimeSpan.Zero));
        gofasti.ApplyUrl.Should().Be(new Uri("https://jobicy.com/jobs/165500-1208-net-developer"));
        gofasti.DetailUrl.Should().BeNull();
        gofasti.Extra.Should().Contain("jobType", "Contract").And.Contain("companySlug", "gofasti").And.NotContainKey("expiresAt");

        JobPosting zone = postings["158811"];
        zone.Company.Should().Be("Zone & Co", "la base decodifica la entidad que manda la fuente");
        zone.AllowedCountries.Should().Equal("CA", "US");
        zone.Seniority.Should().BeNull("director es gestión, no Lead");
        zone.Salary.Should().Be(new SalaryRange(100000, 130000, "USD", SalaryPeriod.Year));

        postings["165357"].AllowedCountries.Should().Equal("GB");
    }

    [Fact]
    public async Task SRC_004_jobicy_geo_maps_regions_and_countries_and_drops_the_rest()
    {
        using var host = Scripted(
            Job(1, geo: "Anywhere"),
            Job(2, geo: "LATAM, USA"),
            Job(3, geo: "Europe,EMEA, APAC,North America"),
            Job(4, geo: "Mars, Colombia"),
            Job(5, geo: null));

        Dictionary<string, JobPosting> byId = (await SourceTestHost.CollectAsync(
            host.Source<JobicySource>(), SourceQuery.Empty, TestContext.Current.CancellationToken)).ToDictionary(p => p.ExternalId);

        byId["1"].AllowedRegions.Should().Equal(Regions.Worldwide);
        byId["1"].AllowedCountries.Should().BeEmpty();
        byId["2"].AllowedRegions.Should().Equal(Regions.Latam);
        byId["2"].AllowedCountries.Should().Equal("US");
        byId["3"].AllowedRegions.Should().Equal(Regions.Europe, Regions.Emea, Regions.Apac, Regions.NorthAmerica);
        byId["4"].AllowedCountries.Should().Equal("CO");
        byId["5"].AllowedCountries.Should().BeEmpty();
        byId["5"].AllowedRegions.Should().BeEmpty("sin jobGeo no se sabe, no es 'todo el mundo'");
        host.Logs.GetSnapshot().Should().Contain(r => r.Level == LogLevel.Debug && r.Message.Contains("Mars"));
    }

    [Fact]
    public async Task SRC_001_jobicy_seniority_maps_only_unambiguous_known_levels()
    {
        List<JobPosting> postings = await SearchScriptedAsync(
            Job(1, levels: """["entry-level"]"""),
            Job(2, levels: """["junior", "entry-level"]"""),
            Job(3, levels: """["midweight"]"""),
            Job(4, levels: """["senior", "midweight"]"""),
            Job(5, levels: """["director"]"""));

        postings.ToDictionary(p => p.ExternalId, p => p.Seniority).Should().Equal(new Dictionary<string, Seniority?>
        {
            ["1"] = Seniority.Junior,
            ["2"] = Seniority.Junior,
            ["3"] = Seniority.Mid,
            ["4"] = null,
            ["5"] = null,
        });
    }

    [Fact]
    public async Task SRC_001_jobicy_salary_period_maps_hourly_and_unknown()
    {
        List<JobPosting> postings = await SearchScriptedAsync(
            Job(1, salary: """ "salaryMin": 40, "salaryMax": 60, "salaryCurrency": "USD", "salaryPeriod": "hourly", """),
            Job(2, salary: """ "salaryMin": 900, "salaryCurrency": "EUR", "salaryPeriod": "weekly", """));

        postings.ToDictionary(p => p.ExternalId, p => p.Salary).Should().Equal(new Dictionary<string, SalaryRange?>
        {
            ["1"] = new(40, 60, "USD", SalaryPeriod.Hour),
            ["2"] = new(900, null, "EUR", SalaryPeriod.Unknown),
        });
    }

    [Theory]
    [InlineData(new[] { ".net", "angular" }, ".net,angular")]
    [InlineData(new[] { "c", "  react   native ", "React Native" }, "react native")]
    [InlineData(new[] { "a,b", "\"go\"" }, "a b,go")]
    [InlineData(new string[0], "")]
    public void Jobicy_keywords_become_or_alternatives(string[] keywords, string expected) =>
        JobicySource.Tag(keywords).Should().Be(expected);

    [Fact]
    public void Jobicy_tag_never_exceeds_140_characters()
    {
        string[] keywords = [.. Enumerable.Range(0, 40).Select(i => $"keyword{i:00}")];

        string tag = JobicySource.Tag(keywords);

        tag.Length.Should().BeLessThanOrEqualTo(140);
        tag.Split(',').Should().AllSatisfy(k => k.Should().StartWith("keyword"), "no corta una alternativa a la mitad");
    }

    [Fact]
    public async Task Jobicy_request_carries_count_and_tag()
    {
        using var host = new SourceTestHost(new FixtureHandler("jobicy", "empty.json"), null, null, typeof(JobicySource).Assembly);
        var query = SourceQuery.Empty with { Keywords = [".net", "angular"] };

        await SourceTestHost.CollectAsync(host.Source<JobicySource>(), query, TestContext.Current.CancellationToken);

        host.Handler.Requests.Should().ContainSingle().Which.RequestUri.Should()
            .Be(new Uri("https://jobicy.com/api/jobs?count=100&tag=.net%2Cangular"));
    }

    private static async Task<List<JobPosting>> SearchFixtureAsync()
    {
        using var host = new SourceTestHost(new FixtureHandler("jobicy", "ok.json"), null, null, typeof(JobicySource).Assembly);
        return await SourceTestHost.CollectAsync(host.Source<JobicySource>(), SourceQuery.Empty, TestContext.Current.CancellationToken);
    }

    private static async Task<List<JobPosting>> SearchScriptedAsync(params string[] jobs)
    {
        using var host = Scripted(jobs);
        return await SourceTestHost.CollectAsync(host.Source<JobicySource>(), SourceQuery.Empty, TestContext.Current.CancellationToken);
    }

    private static SourceTestHost Scripted(params string[] jobs)
    {
        string body = $$"""{ "success": true, "jobCount": {{jobs.Length}}, "jobs": [{{string.Join(',', jobs)}}] }""";
        var handler = new FixtureHandler("jobicy", "empty.json").Then(() => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        });
        return new SourceTestHost(handler, null, null, typeof(JobicySource).Assembly);
    }

    /// <summary>Oferta mínima válida con la forma de Jobicy; cada test cambia solo lo que prueba.</summary>
    private static string Job(int id, string? geo = "USA", string levels = "[]", string salary = "") => $$"""
        {
          "id": {{id}},
          "url": "https://jobicy.com/jobs/{{id}}-developer",
          "jobTitle": "Developer",
          "companyName": "Acme",
          "jobGeo": {{(geo is null ? "null" : $"\"{geo}\"")}},
          "jobLevelSlugs": {{levels}},
          {{salary}}
          "jobDescription": "<p>Texto</p>",
          "pubDate": "2026-12-02T14:17:22+00:00"
        }
        """;
}
