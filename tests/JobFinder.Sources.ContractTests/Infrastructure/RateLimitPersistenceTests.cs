using System.Net;
using JobFinder.Sources.Abstractions;
using JobFinder.Sources.ContractTests.Contract;
using JobFinder.Sources.ContractTests.Fakes;

namespace JobFinder.Sources.ContractTests.Infrastructure;

/// <summary>
/// SRC-013 (ADR-009): el estado del limitador se guarda por <see cref="ISourceRateLimitStore"/>.
/// "Reiniciar" es crear otro host con el mismo almacén. FakeBoardSource declara 4 llamadas por día.
/// </summary>
public sealed class RateLimitPersistenceTests
{
    [Fact]
    public async Task SRC_013_rate_limit_survives_restart()
    {
        var store = new FakeRateLimitStore();
        using (var before = new SourceTestHost(new FixtureHandler("fake-board", "ok.json"), store))
        {
            for (int i = 0; i < 4; i++)
            {
                await SourceTestHost.CollectAsync(before.Source<FakeBoardSource>(), SourceQuery.Empty, TestContext.Current.CancellationToken);
            }
        }

        using var after = new SourceTestHost(new FixtureHandler("fake-board", "ok.json"), store);
        Func<Task> fifth = () => SourceTestHost.CollectAsync(after.Source<FakeBoardSource>(), SourceQuery.Empty, TestContext.Current.CancellationToken);

        await fifth.Should().ThrowAsync<SourceRateLimitedException>("las 4 llamadas del día ya se hicieron antes del reinicio");
        after.Handler.Calls.Should().Be(0);
    }

    [Fact(Timeout = 15_000)]
    public async Task SRC_013_block_from_429_survives_restart()
    {
        var store = new FakeRateLimitStore();
        var limited = new FixtureHandler("fake-board", "ok.json").Then(() =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
            response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(120));
            return response;
        });
        using (var before = new SourceTestHost(limited, store))
        {
            Func<Task> first = () => SourceTestHost.CollectAsync(before.Source<FakeBoardSource>(), SourceQuery.Empty, TestContext.Current.CancellationToken);
            await first.Should().ThrowAsync<SourceRateLimitedException>();
        }

        using var after = new SourceTestHost(new FixtureHandler("fake-board", "ok.json"), store);
        Func<Task> again = () => SourceTestHost.CollectAsync(after.Source<FakeBoardSource>(), SourceQuery.Empty, TestContext.Current.CancellationToken);

        (await again.Should().ThrowAsync<SourceRateLimitedException>()).Which.RetryAfter.Should().Be(TimeSpan.FromSeconds(120));
        after.Handler.Calls.Should().Be(0, "la fuente pidió esperar y el reinicio no lo olvida");
    }

    [Fact]
    public async Task SRC_013_call_does_not_go_out_when_state_cannot_be_saved()
    {
        var store = new FakeRateLimitStore { FailSave = true };
        using var host = new SourceTestHost(new FixtureHandler("fake-board", "ok.json"), store);

        Func<Task> search = () => SourceTestHost.CollectAsync(host.Source<FakeBoardSource>(), SourceQuery.Empty, TestContext.Current.CancellationToken);

        await search.Should().ThrowAsync<SourceResponseException>("sin guardar el consumo no se sabe si se pasa del límite");
        host.Handler.Calls.Should().Be(0);
    }

    [Fact]
    public async Task SRC_013_sources_are_not_called_until_state_loads()
    {
        var store = new FakeRateLimitStore { LoadFailures = 1 };
        using var host = new SourceTestHost(new FixtureHandler("fake-board", "ok.json"), store);
        FakeBoardSource source = host.Source<FakeBoardSource>();

        Func<Task> first = () => SourceTestHost.CollectAsync(source, SourceQuery.Empty, TestContext.Current.CancellationToken);
        await first.Should().ThrowAsync<SourceResponseException>("sin el estado guardado no se sabe cuánto cupo queda");
        host.Handler.Calls.Should().Be(0);

        await SourceTestHost.CollectAsync(source, SourceQuery.Empty, TestContext.Current.CancellationToken);
        host.Handler.Calls.Should().Be(1, "cuando el estado carga, la fuente vuelve a llamarse");
        store.Saves.Should().Be(1);
    }
}
