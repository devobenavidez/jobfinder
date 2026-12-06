using System.Diagnostics;
using System.Net;
using JobFinder.Sources.Abstractions;
using JobFinder.Sources.ContractTests.Contract;
using JobFinder.Sources.ContractTests.Fakes;

namespace JobFinder.Sources.ContractTests.Infrastructure;

/// <summary>FakeBoardSource declara 4 llamadas por día.</summary>
public sealed class RateLimitTests
{
    private static readonly SourceQuery AcmeBoard = SourceQuery.Empty with
    {
        Settings = System.Text.Json.JsonSerializer.SerializeToElement(new { boards = new[] { "acme" } }),
    };

    [Fact]
    public async Task SRC_010_call_beyond_limit_is_rejected_without_waiting()
    {
        using var host = new SourceTestHost(new FixtureHandler("fake-board", "ok.json"));
        FakeBoardSource source = host.Source<FakeBoardSource>();
        for (int i = 0; i < 4; i++)
        {
            await SourceTestHost.CollectAsync(source, SourceQuery.Empty, TestContext.Current.CancellationToken);
        }

        var stopwatch = Stopwatch.StartNew();
        Func<Task> fifth = () => SourceTestHost.CollectAsync(source, SourceQuery.Empty, TestContext.Current.CancellationToken);

        SourceRateLimitedException rejected = (await fifth.Should().ThrowAsync<SourceRateLimitedException>()).Which;
        stopwatch.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(2), "no espera a que se libere cupo");
        rejected.SourceId.Should().Be("fake-board");
        rejected.RetryAfter.Should().Be(TimeSpan.FromDays(1));
        host.Handler.Calls.Should().Be(4, "la quinta llamada nunca sale");
    }

    [Fact]
    public async Task SRC_010_each_retry_attempt_counts()
    {
        var handler = new FixtureHandler("fake-board", "ok.json")
            .Then(HttpStatusCode.ServiceUnavailable)
            .Then(HttpStatusCode.ServiceUnavailable);
        using var host = new SourceTestHost(handler);
        FakeBoardSource source = host.Source<FakeBoardSource>();

        await SourceTestHost.CollectAsync(source, SourceQuery.Empty, TestContext.Current.CancellationToken);
        handler.Calls.Should().Be(3, "dos 503 reintentados y un 200");

        await SourceTestHost.CollectAsync(source, SourceQuery.Empty, TestContext.Current.CancellationToken);
        Func<Task> third = () => SourceTestHost.CollectAsync(source, SourceQuery.Empty, TestContext.Current.CancellationToken);

        await third.Should().ThrowAsync<SourceRateLimitedException>("los 3 intentos de la primera búsqueda consumieron cupo");
        handler.Calls.Should().Be(4);
    }

    [Fact(Timeout = 15_000)] // sin el arreglo, el reintento espera el Retry-After y el test se colgaría
    public async Task SRC_010_source_429_is_reported_as_limit_without_retrying()
    {
        var handler = new FixtureHandler("fake-board", "ok.json").Then(() =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
            response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(120));
            return response;
        });
        using var host = new SourceTestHost(handler);

        Func<Task> search = () => SourceTestHost.CollectAsync(host.Source<FakeBoardSource>(), SourceQuery.Empty, TestContext.Current.CancellationToken);

        SourceRateLimitedException limited = (await search.Should().ThrowAsync<SourceRateLimitedException>()).Which;
        limited.SourceId.Should().Be("fake-board");
        limited.RetryAfter.Should().Be(TimeSpan.FromSeconds(120));
        handler.Calls.Should().Be(1, "la fuente ya dijo que se pasó del límite: no se insiste");
    }

    [Fact(Timeout = 15_000)] // sin el arreglo, el reintento espera el Retry-After y el test se colgaría
    public async Task SRC_010_source_429_without_retry_after_uses_declared_window()
    {
        var handler = new FixtureHandler("fake-board", "ok.json").Then(HttpStatusCode.TooManyRequests);
        using var host = new SourceTestHost(handler);

        Func<Task> search = () => SourceTestHost.CollectAsync(host.Source<FakeBoardSource>(), SourceQuery.Empty, TestContext.Current.CancellationToken);

        (await search.Should().ThrowAsync<SourceRateLimitedException>()).Which.RetryAfter.Should().Be(TimeSpan.FromDays(1));
        handler.Calls.Should().Be(1);
    }

    [Fact(Timeout = 15_000)] // sin el arreglo, el reintento espera el Retry-After y el test se colgaría
    public async Task SRC_010_source_429_blocks_the_source_until_retry_after()
    {
        var handler = new FixtureHandler("fake-board", "ok.json").Then(() => TooManyRequests(TimeSpan.FromSeconds(120)));
        using var host = new SourceTestHost(handler);
        FakeBoardSource source = host.Source<FakeBoardSource>();
        Func<Task> search = () => SourceTestHost.CollectAsync(source, SourceQuery.Empty, TestContext.Current.CancellationToken);
        await search.Should().ThrowAsync<SourceRateLimitedException>();

        host.Clock.Advance(TimeSpan.FromSeconds(60));
        (await search.Should().ThrowAsync<SourceRateLimitedException>()).Which.RetryAfter.Should().Be(TimeSpan.FromSeconds(60));
        handler.Calls.Should().Be(1, "la fuente pidió esperar: no se la vuelve a llamar antes");

        host.Clock.Advance(TimeSpan.FromSeconds(61));
        (await SourceTestHost.CollectAsync(source, SourceQuery.Empty, TestContext.Current.CancellationToken)).Should().NotBeEmpty();
        handler.Calls.Should().Be(2);
    }

    [Fact(Timeout = 15_000)] // sin el arreglo, el reintento espera el Retry-After y el test se colgaría
    public async Task SRC_010_source_429_with_retry_after_date_is_honored()
    {
        using var host = new SourceTestHost(new FixtureHandler("fake-board", "ok.json"));
        host.Handler.Then(() => TooManyRequests(host.Clock.GetUtcNow().AddMinutes(5)));

        Func<Task> search = () => SourceTestHost.CollectAsync(host.Source<FakeBoardSource>(), SourceQuery.Empty, TestContext.Current.CancellationToken);

        (await search.Should().ThrowAsync<SourceRateLimitedException>()).Which.RetryAfter.Should().Be(TimeSpan.FromMinutes(5));
    }

    [Fact(Timeout = 15_000)] // sin el arreglo, el reintento espera el Retry-After y el test se colgaría
    public async Task SRC_010_source_429_with_past_retry_after_date_uses_declared_window()
    {
        using var host = new SourceTestHost(new FixtureHandler("fake-board", "ok.json"));
        host.Handler.Then(() => TooManyRequests(host.Clock.GetUtcNow().AddMinutes(-5)));

        Func<Task> search = () => SourceTestHost.CollectAsync(host.Source<FakeBoardSource>(), SourceQuery.Empty, TestContext.Current.CancellationToken);

        (await search.Should().ThrowAsync<SourceRateLimitedException>()).Which.RetryAfter.Should().Be(TimeSpan.FromDays(1));
    }

    [Fact(Timeout = 15_000)] // sin el arreglo, el reintento espera el Retry-After y el test se colgaría
    public async Task SRC_010_source_429_does_not_open_the_circuit()
    {
        var handler = new FixtureHandler("fake-board", "ok.json")
            .Then(() => TooManyRequests(TimeSpan.FromSeconds(1)))
            .Then(() => TooManyRequests(TimeSpan.FromSeconds(1)));
        using var host = new SourceTestHost(handler, resilience: o =>
        {
            o.CircuitBreaker.MinimumThroughput = 2;
            o.CircuitBreaker.FailureRatio = 0.5;
        });
        FakeBoardSource source = host.Source<FakeBoardSource>();
        Func<Task> search = () => SourceTestHost.CollectAsync(source, SourceQuery.Empty, TestContext.Current.CancellationToken);

        await search.Should().ThrowAsync<SourceRateLimitedException>();
        host.Clock.Advance(TimeSpan.FromSeconds(2));
        await search.Should().ThrowAsync<SourceRateLimitedException>();
        host.Clock.Advance(TimeSpan.FromSeconds(2));

        (await SourceTestHost.CollectAsync(source, SourceQuery.Empty, TestContext.Current.CancellationToken))
            .Should().NotBeEmpty("un límite alcanzado no es una falla de la fuente");
    }

    private static HttpResponseMessage TooManyRequests(TimeSpan retryAfter) => new(HttpStatusCode.TooManyRequests)
    {
        Headers = { RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(retryAfter) },
    };

    private static HttpResponseMessage TooManyRequests(DateTimeOffset retryAt) => new(HttpStatusCode.TooManyRequests)
    {
        Headers = { RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(retryAt) },
    };

    [Fact]
    public async Task SRC_010_window_resets_after_period()
    {
        using var host = new SourceTestHost(new FixtureHandler("fake-board", "ok.json"));
        FakeBoardSource source = host.Source<FakeBoardSource>();
        for (int i = 0; i < 4; i++)
        {
            await SourceTestHost.CollectAsync(source, SourceQuery.Empty, TestContext.Current.CancellationToken);
        }

        host.Clock.Advance(TimeSpan.FromDays(1));

        List<JobPosting> postings = await SourceTestHost.CollectAsync(source, SourceQuery.Empty, TestContext.Current.CancellationToken);
        postings.Should().NotBeEmpty();
        host.Handler.Calls.Should().Be(5);
    }

    [Fact]
    public async Task SRC_010_limits_are_per_source()
    {
        using var host = new SourceTestHost(new FixtureHandler("fake-board", "ok.json"));
        FakeBoardSource board = host.Source<FakeBoardSource>();
        for (int i = 0; i < 4; i++)
        {
            await SourceTestHost.CollectAsync(board, SourceQuery.Empty, TestContext.Current.CancellationToken);
        }

        List<JobPosting> other = await SourceTestHost.CollectAsync(host.Source<FakeAtsSource>(), AcmeBoard, TestContext.Current.CancellationToken);

        other.Should().NotBeEmpty("el cupo agotado de fake-board no afecta a fake-ats");
        host.Handler.Calls.Should().Be(5);
    }
}
