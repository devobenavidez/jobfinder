using System.Net;
using System.Text;
using JobFinder.Sources.Abstractions;
using JobFinder.Sources.ContractTests.Contract;
using JobFinder.Sources.Jobicy;

namespace JobFinder.Sources.ContractTests.Sources;

/// <summary>Consulta de estado de Jobicy (SRC-016, ADR-011) con el fixture real <c>status-ok.json</c>.</summary>
public sealed class JobicyStatusTests
{
    private static readonly string[] FixtureIds = ["167627", "167604", "158811", "165500", "165357", "1"];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task SRC_016_jobicy_status_maps_active_closed_unknown()
    {
        using var host = Host("status-ok.json");

        IReadOnlyDictionary<string, PostingStatus> statuses = await host.Source<JobicySource>().GetStatusesAsync(FixtureIds, Ct);

        statuses.Should().HaveCount(6);
        statuses.Where(s => s.Key != "1").Should().AllSatisfy(s => s.Value.Should().Be(PostingStatus.Open));
        statuses["1"].Should().Be(PostingStatus.Unknown, "un id inexistente no confirma el cierre");
        host.Handler.Requests.Should().ContainSingle().Which.RequestUri.Should()
            .Be(new Uri("https://jobicy.com/api/jobs/status?ids=167627,167604,158811,165500,165357,1"));
    }

    [Fact]
    public async Task SRC_016_jobicy_closed_and_missing_ids()
    {
        using var host = Scripted("""{ "success": true, "jobs": [ { "id": 10, "status": "closed" }, { "id": 11, "status": "expired-or-new" } ] }""");

        IReadOnlyDictionary<string, PostingStatus> statuses = await host.Source<JobicySource>().GetStatusesAsync(["10", "11", "12"], Ct);

        statuses.Should().Equal(new Dictionary<string, PostingStatus>
        {
            ["10"] = PostingStatus.Closed,
            ["11"] = PostingStatus.Unknown, // valor fuera del vocabulario: no se supone nada
            ["12"] = PostingStatus.Unknown, // no vino en la respuesta
        });
    }

    [Fact]
    public async Task SRC_016_status_batches_at_most_100()
    {
        using var host = Host("status-ok.json");
        JobicySource source = host.Source<JobicySource>();
        string[] tooMany = [.. Enumerable.Range(1, 101).Select(i => i.ToString(System.Globalization.CultureInfo.InvariantCulture))];

        source.Descriptor.StatusCheck!.BatchSize.Should().Be(100);
        Func<Task> call = () => source.GetStatusesAsync(tooMany, Ct);

        await call.Should().ThrowAsync<ArgumentOutOfRangeException>();
        host.Handler.Calls.Should().Be(0, "un lote demasiado grande no sale");
        (await source.GetStatusesAsync([], Ct)).Should().BeEmpty();
        host.Handler.Calls.Should().Be(0, "sin ids no hay llamada");
    }

    [Fact]
    public async Task SRC_016_status_has_its_own_rate_limit()
    {
        using var host = Host("status-ok.json");
        JobicySource source = host.Source<JobicySource>();
        StatusCheckPolicy policy = source.Descriptor.StatusCheck!;
        policy.AvoidMinuteZero.Should().BeTrue("Jobicy pide no iniciar pasadas en el minuto 00");

        // La búsqueda (1 por hora) no consume el cupo de la consulta de estado, ni al revés.
        host.Handler.Then(() => Json("""{ "success": true, "jobCount": 0, "jobs": [] }"""));
        await SourceTestHost.CollectAsync(source, SourceQuery.Empty, Ct);
        for (int i = 0; i < policy.RateLimit.Permits; i++)
        {
            await source.GetStatusesAsync(["1"], Ct);
        }

        Func<Task> overLimit = () => source.GetStatusesAsync(["1"], Ct);
        await overLimit.Should().ThrowAsync<SourceRateLimitedException>();
    }

    [Fact]
    public async Task SRC_016_status_failures_are_typed()
    {
        using var host = Scripted("{ not json");

        Func<Task> call = () => host.Source<JobicySource>().GetStatusesAsync(["1"], Ct);

        (await call.Should().ThrowAsync<SourceResponseException>()).Which.SourceId.Should().Be("jobicy");
    }

    private static SourceTestHost Host(string fixture) =>
        new(new FixtureHandler("jobicy", fixture), null, null, typeof(JobicySource).Assembly);

    private static SourceTestHost Scripted(string body) =>
        new(new FixtureHandler("jobicy", "status-ok.json").Then(() => Json(body)), null, null, typeof(JobicySource).Assembly);

    private static HttpResponseMessage Json(string body) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(body, Encoding.UTF8, "application/json"),
    };
}
