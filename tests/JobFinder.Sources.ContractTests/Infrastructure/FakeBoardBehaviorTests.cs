using JobFinder.Sources.Abstractions;
using JobFinder.Sources.ContractTests.Contract;
using JobFinder.Sources.ContractTests.Fakes;
using Microsoft.Extensions.Logging;

namespace JobFinder.Sources.ContractTests.Infrastructure;

/// <summary>Comportamiento de la clase base que la suite no ve con un fixture válido.</summary>
public sealed class FakeBoardBehaviorTests
{
    [Fact]
    public async Task SRC_001_unknown_fields_stay_empty()
    {
        List<JobPosting> postings = await SearchAsync("ok.json");

        JobPosting unknown = postings.Single(p => p.ExternalId == "fb-103");
        unknown.AllowedCountries.Should().BeEmpty();
        unknown.AllowedRegions.Should().BeEmpty();
        unknown.Mode.Should().Be(WorkMode.Unknown);
        unknown.Salary.Should().BeNull();
        unknown.Seniority.Should().BeNull();
        unknown.PublishedAt.Should().BeNull();

        JobPosting known = postings.Single(p => p.ExternalId == "fb-101");
        known.AllowedCountries.Should().Equal("CO", "MX");
        known.Mode.Should().Be(WorkMode.Remote);
        known.Salary.Should().Be(new SalaryRange(60000, 80000, "USD", SalaryPeriod.Year));
    }

    [Fact]
    public async Task SRC_002_base_keeps_direct_ats_as_apply_url()
    {
        List<JobPosting> postings = await SearchAsync("ok.json");

        JobPosting posting = postings.Single(p => p.ExternalId == "fb-101");
        posting.ApplyUrl.Should().Be(new Uri("https://boards.fake-ats.test/acme/jobs/9001"));
        posting.DetailUrl.Should().Be(new Uri("https://fake-board.test/jobs/fb-101"));
    }

    [Fact]
    public async Task SRC_008_invalid_posting_is_discarded_and_logged()
    {
        using var host = new SourceTestHost(new FixtureHandler("fake-board", "with-invalid.json"));

        List<JobPosting> postings = await SourceTestHost.CollectAsync(host.Source<FakeBoardSource>(), SourceQuery.Empty, TestContext.Current.CancellationToken);

        postings.Select(p => p.ExternalId).Should().Equal("fb-201");
        JobPosting valid = postings.Single();
        valid.AllowedCountries.Should().Equal("CO");
        valid.AllowedRegions.Should().Equal("LATAM");
        host.Logs.GetSnapshot()
            .Where(r => r.Level == LogLevel.Warning)
            .Select(r => r.Message)
            .Should().HaveCount(3)
            .And.Contain(m => m.Contains("fb-202") && m.Contains("URL para aplicar"))
            .And.Contain(m => m.Contains("fb-203") && m.Contains("URL para aplicar"))
            .And.Contain(m => m.Contains("fb-204") && m.Contains("sin título"));
    }

    [Fact]
    public async Task SRC_008_duplicate_external_id_keeps_first()
    {
        using var host = new SourceTestHost(new FixtureHandler("fake-board", "duplicates.json"));

        List<JobPosting> postings = await SourceTestHost.CollectAsync(host.Source<FakeBoardSource>(), SourceQuery.Empty, TestContext.Current.CancellationToken);

        postings.Should().ContainSingle().Which.Title.Should().Be("First");
        host.Logs.GetSnapshot().Should().Contain(r => r.Level == LogLevel.Warning && r.Message.Contains("repetido"));
    }

    [Fact]
    public async Task SRC_006_unexpected_shape_throws_source_response_exception()
    {
        Func<Task> search = () => SearchAsync("missing-list.json");

        (await search.Should().ThrowAsync<SourceResponseException>())
            .Which.InnerException.Should().BeOfType<ArgumentNullException>();
    }

    [Fact]
    public async Task SRC_006_http_error_after_retries_throws_source_response_exception()
    {
        var handler = new FixtureHandler("fake-board", "ok.json")
            .Then(System.Net.HttpStatusCode.InternalServerError)
            .Then(System.Net.HttpStatusCode.InternalServerError)
            .Then(System.Net.HttpStatusCode.InternalServerError)
            .Then(System.Net.HttpStatusCode.InternalServerError);
        using var host = new SourceTestHost(handler);

        Func<Task> search = () => SourceTestHost.CollectAsync(host.Source<FakeBoardSource>(), SourceQuery.Empty, TestContext.Current.CancellationToken);

        (await search.Should().ThrowAsync<SourceResponseException>()).Which.Message.Should().Contain("HTTP 500");
        handler.Calls.Should().Be(4, "la resiliencia estándar hace 1 intento + 3 reintentos");
    }

    private static async Task<List<JobPosting>> SearchAsync(string fixture)
    {
        using var host = new SourceTestHost(new FixtureHandler("fake-board", fixture));
        return await SourceTestHost.CollectAsync(host.Source<FakeBoardSource>(), SourceQuery.Empty, TestContext.Current.CancellationToken);
    }
}
