using System.Net;
using System.Text;
using System.Text.Json;
using JobFinder.Sources.Abstractions;
using JobFinder.Sources.ContractTests.Contract;
using JobFinder.Sources.ContractTests.Fakes;
using Microsoft.Extensions.Logging;
using Polly.CircuitBreaker;
using Polly.Timeout;

namespace JobFinder.Sources.ContractTests.Infrastructure;

/// <summary>
/// Toda falla de una fuente llega como <see cref="SourceResponseException"/> (SRC-006); solo la
/// cancelación del llamador y el límite alcanzado salen con su propio tipo.
/// </summary>
public sealed class FailureTranslationTests
{
    private static readonly SourceQuery AcmeBoard = SourceQuery.Empty with
    {
        Settings = JsonSerializer.SerializeToElement(new { boards = new[] { "acme" } }),
    };

    [Fact]
    public async Task SRC_006_attempt_timeout_becomes_source_response_exception()
    {
        var handler = new FixtureHandler("fake-board", "ok.json");
        for (int i = 0; i < 4; i++)
        {
            handler.ThenThrow(new TimeoutRejectedException());
        }

        SourceResponseException error = await SearchBoardFailsAsync(handler);

        error.InnerException.Should().BeOfType<TimeoutRejectedException>();
        handler.Calls.Should().Be(4, "el timeout de un intento es transitorio y se reintenta");
    }

    [Fact]
    public async Task SRC_006_http_client_timeout_becomes_source_response_exception()
    {
        var handler = new FixtureHandler("fake-board", "ok.json")
            .ThenThrow(new TaskCanceledException("timeout", new TimeoutException()));

        SourceResponseException error = await SearchBoardFailsAsync(handler);

        error.InnerException.Should().BeOfType<TaskCanceledException>();
    }

    [Fact]
    public async Task SRC_006_unreadable_body_becomes_source_response_exception()
    {
        var handler = new FixtureHandler("fake-board", "ok.json").Then(() =>
        {
            var content = new ByteArrayContent(Encoding.UTF8.GetBytes("{}"));
            content.Headers.TryAddWithoutValidation("Content-Type", "application/json; charset=no-such-charset");
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
        });

        SourceResponseException error = await SearchBoardFailsAsync(handler);

        error.InnerException.Should().BeOfType<InvalidOperationException>();
    }

    [Fact]
    public async Task SRC_006_unexpected_error_becomes_source_response_exception()
    {
        var handler = new FixtureHandler("fake-board", "ok.json").ThenThrow(new InvalidOperationException("boom"));

        SourceResponseException error = await SearchBoardFailsAsync(handler);

        error.InnerException.Should().BeOfType<InvalidOperationException>().Which.Message.Should().Be("boom");
    }

    [Fact]
    public async Task SRC_006_invalid_ats_settings_throws_source_response_exception()
    {
        using var host = new SourceTestHost(new FixtureHandler("fake-ats", "ok.json"));
        SourceQuery query = SourceQuery.Empty with { Settings = JsonSerializer.SerializeToElement("not-an-object") };

        Func<Task> search = () => SourceTestHost.CollectAsync(host.Source<FakeAtsSource>(), query, TestContext.Current.CancellationToken);

        (await search.Should().ThrowAsync<SourceResponseException>()).Which.SourceId.Should().Be("fake-ats");
        host.Handler.Calls.Should().Be(0);
    }

    [Fact]
    public async Task SRC_006_open_circuit_is_reported_and_isolated_per_host()
    {
        var handler = new FixtureHandler("fake-board", "ok.json")
            .Then(HttpStatusCode.InternalServerError)
            .Then(HttpStatusCode.InternalServerError);
        using var host = new SourceTestHost(handler, resilience: o =>
        {
            o.CircuitBreaker.MinimumThroughput = 2;
            o.CircuitBreaker.FailureRatio = 0.5;
        });

        Func<Task> failing = () => SourceTestHost.CollectAsync(host.Source<FakeBoardSource>(), SourceQuery.Empty, TestContext.Current.CancellationToken);
        (await failing.Should().ThrowAsync<SourceResponseException>())
            .Which.InnerException.Should().BeOfType<BrokenCircuitException>();
        handler.Calls.Should().Be(2, "con el circuito abierto no salen más intentos");

        List<JobPosting> other = await SourceTestHost.CollectAsync(host.Source<FakeAtsSource>(), AcmeBoard, TestContext.Current.CancellationToken);

        other.Should().NotBeEmpty("el circuito de fake-board no corta a otra fuente");
    }

    [Fact]
    public async Task SRC_008_null_posting_is_discarded_and_logged()
    {
        using var host = new SourceTestHost(new FixtureHandler("fake-board", "with-null.json"));

        List<JobPosting> postings = await SourceTestHost.CollectAsync(host.Source<FakeBoardSource>(), SourceQuery.Empty, TestContext.Current.CancellationToken);

        postings.Select(p => p.ExternalId).Should().Equal("fb-301");
        host.Logs.GetSnapshot().Should().Contain(r => r.Level == LogLevel.Warning && r.Message.Contains("oferta nula"));
    }

    private static async Task<SourceResponseException> SearchBoardFailsAsync(FixtureHandler handler)
    {
        using var host = new SourceTestHost(handler);
        Func<Task> search = () => SourceTestHost.CollectAsync(host.Source<FakeBoardSource>(), SourceQuery.Empty, TestContext.Current.CancellationToken);
        SourceResponseException error = (await search.Should().ThrowAsync<SourceResponseException>()).Which;
        error.SourceId.Should().Be("fake-board");
        return error;
    }
}
