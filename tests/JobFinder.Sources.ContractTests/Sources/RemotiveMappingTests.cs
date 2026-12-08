using System.Net;
using System.Text;
using JobFinder.Sources.Abstractions;
using JobFinder.Sources.ContractTests.Contract;
using JobFinder.Sources.Remotive;
using Microsoft.Extensions.Logging;

namespace JobFinder.Sources.ContractTests.Sources;

/// <summary>Decisiones de mapeo de Remotive que la suite genérica no ve.</summary>
public sealed class RemotiveMappingTests
{
    [Fact]
    public async Task SRC_001_remotive_unstated_fields_stay_empty_and_stated_ones_map()
    {
        Dictionary<string, JobPosting> postings = (await SearchFixtureAsync()).ToDictionary(p => p.ExternalId);

        // El salario es texto libre: nunca se interpreta, se conserva en Extra.
        postings.Values.Should().AllSatisfy(p =>
        {
            p.Salary.Should().BeNull();
            p.Seniority.Should().BeNull("Remotive no informa seniority");
            p.Mode.Should().Be(WorkMode.Remote);
        });

        JobPosting fluence = postings["2091165"];
        fluence.Extra.Should().Contain("salary", "$3.5k–$5k/month").And.Contain("jobType", "contract").And.ContainKey("tags");
        fluence.AllowedRegions.Should().Equal(Regions.Worldwide);
        fluence.AllowedCountries.Should().BeEmpty();
        fluence.PublishedAt.Should().Be(new DateTimeOffset(2026, 11, 29, 18, 56, 57, TimeSpan.Zero), "sin zona horaria se toma como UTC");
        fluence.ApplyUrl.Should().Be(new Uri("https://remotive.com/remote-jobs/software-development/full-stack-developer-2091165"));
        fluence.DetailUrl.Should().BeNull();

        JobPosting creativeForce = postings["2091212"];
        creativeForce.Company.Should().Be("Creative Force");
        creativeForce.Extra.Should().NotContainKey("salary", "vacío no es un salario");
        creativeForce.AllowedRegions.Should().Equal(Regions.Europe, Regions.Emea);
        creativeForce.AllowedCountries.Should().Equal("DE");

        postings["2091179"].AllowedRegions.Should().Equal(Regions.Americas, Regions.Latam);
        postings["2091179"].AllowedCountries.Should().Equal("CA");
        postings["2069746"].AllowedCountries.Should().Equal("US", "CA");
        postings["2091136"].AllowedRegions.Should().Equal(Regions.Latam, Regions.Europe, Regions.Apac);
        postings["2091136"].AllowedCountries.Should().Equal("US", "CA");
    }

    [Fact]
    public async Task SRC_015_remotive_without_expiry_leaves_it_empty()
    {
        List<JobPosting> postings = await SearchFixtureAsync();

        postings.Should().NotBeEmpty().And.AllSatisfy(p => p.ExpiresAt.Should().BeNull("la API no da vencimiento (SRC-001)"));
    }

    [Fact]
    public async Task SRC_004_remotive_timezones_are_ignored_and_unknown_locations_logged()
    {
        using (var fixture = new SourceTestHost(new FixtureHandler("remotive", "ok.json"), null, null, typeof(RemotiveSource).Assembly))
        {
            await SourceTestHost.CollectAsync(fixture.Source<RemotiveSource>(), SourceQuery.Empty, TestContext.Current.CancellationToken);
            fixture.Logs.GetSnapshot().Should().NotContain(r => r.Message.Contains("sin equivalente"), "las zonas horarias no son un error");
        }

        using var host = Scripted(Job(1, location: "Mars, Colombia, CET timezone"));
        List<JobPosting> postings = await SourceTestHost.CollectAsync(host.Source<RemotiveSource>(), SourceQuery.Empty, TestContext.Current.CancellationToken);

        postings.Single().AllowedCountries.Should().Equal("CO");
        host.Logs.GetSnapshot().Where(r => r.Level == LogLevel.Debug && r.Message.Contains("sin equivalente"))
            .Should().ContainSingle().Which.Message.Should().Contain("Mars");
    }

    [Fact]
    public async Task SRC_001_remotive_unparseable_or_missing_date_is_unknown_and_offset_is_kept()
    {
        List<JobPosting> postings = await SearchScriptedAsync(
            Job(1, date: "\"ayer\""),
            Job(2, date: "null"),
            Job(3, date: "\"2026-11-29T18:56:57-05:00\""));

        Dictionary<string, JobPosting> byId = postings.ToDictionary(p => p.ExternalId);
        byId["1"].PublishedAt.Should().BeNull();
        byId["2"].PublishedAt.Should().BeNull();
        byId["3"].PublishedAt.Should().Be(new DateTimeOffset(2026, 11, 29, 23, 56, 57, TimeSpan.Zero));
    }

    [Fact]
    public void JOB_016_remotive_declares_a_complete_listing()
    {
        using var host = new SourceTestHost(new FixtureHandler("remotive", "ok.json"), null, null, typeof(RemotiveSource).Assembly);

        host.Source<RemotiveSource>().Descriptor.ListingIsComplete.Should().BeTrue("pide la categoría entera (ADR-011)");
    }

    [Theory]
    [InlineData("\"job-count\": 5, \"total-job-count\": 20")]
    [InlineData("\"job-count\": 5")]
    public async Task JOB_016_listing_complete_source_rejects_partial_response(string counts)
    {
        string body = $$"""{ {{counts}}, "jobs": [] }""";
        var handler = new FixtureHandler("remotive", "empty.json").Then(() => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        });
        using var host = new SourceTestHost(handler, null, null, typeof(RemotiveSource).Assembly);

        Func<Task> search = () => SourceTestHost.CollectAsync(host.Source<RemotiveSource>(), SourceQuery.Empty, TestContext.Current.CancellationToken);

        (await search.Should().ThrowAsync<SourceResponseException>("sin la categoría completa, lo que falta no prueba nada"))
            .Which.SourceId.Should().Be("remotive");
    }

    [Fact]
    public async Task Remotive_requests_the_whole_software_category_whatever_the_keywords()
    {
        using var host = new SourceTestHost(new FixtureHandler("remotive", "empty.json"), null, null, typeof(RemotiveSource).Assembly);
        var query = SourceQuery.Empty with { Keywords = [".net", "angular"] };

        await SourceTestHost.CollectAsync(host.Source<RemotiveSource>(), query, TestContext.Current.CancellationToken);

        host.Handler.Requests.Should().ContainSingle().Which.RequestUri.Should()
            .Be(new Uri("https://remotive.com/api/remote-jobs?category=software-dev"));
    }

    private static async Task<List<JobPosting>> SearchFixtureAsync()
    {
        using var host = new SourceTestHost(new FixtureHandler("remotive", "ok.json"), null, null, typeof(RemotiveSource).Assembly);
        return await SourceTestHost.CollectAsync(host.Source<RemotiveSource>(), SourceQuery.Empty, TestContext.Current.CancellationToken);
    }

    private static async Task<List<JobPosting>> SearchScriptedAsync(params string[] jobs)
    {
        using var host = Scripted(jobs);
        return await SourceTestHost.CollectAsync(host.Source<RemotiveSource>(), SourceQuery.Empty, TestContext.Current.CancellationToken);
    }

    private static SourceTestHost Scripted(params string[] jobs)
    {
        string body = $$"""{ "job-count": {{jobs.Length}}, "total-job-count": {{jobs.Length}}, "jobs": [{{string.Join(',', jobs)}}] }""";
        var handler = new FixtureHandler("remotive", "empty.json").Then(() => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        });
        return new SourceTestHost(handler, null, null, typeof(RemotiveSource).Assembly);
    }

    /// <summary>Oferta mínima válida con la forma de Remotive; cada test cambia solo lo que prueba.</summary>
    private static string Job(int id, string location = "Worldwide", string date = "\"2026-11-29T18:56:57\"") => $$"""
        {
          "id": {{id}},
          "url": "https://remotive.com/remote-jobs/software-development/developer-{{id}}",
          "title": "Developer",
          "company_name": "Acme",
          "candidate_required_location": "{{location}}",
          "publication_date": {{date}},
          "salary": "",
          "description": "<p>Texto</p>"
        }
        """;
}
