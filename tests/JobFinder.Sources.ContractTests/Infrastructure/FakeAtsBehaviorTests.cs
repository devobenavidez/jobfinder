using System.Text.Json;
using JobFinder.Sources.Abstractions;
using JobFinder.Sources.ContractTests.Contract;
using JobFinder.Sources.ContractTests.Fakes;

namespace JobFinder.Sources.ContractTests.Infrastructure;

/// <summary>Recorrido de tableros de la clase base ATS.</summary>
public sealed class FakeAtsBehaviorTests
{
    [Fact]
    public async Task SRC_007_cancellation_skips_remaining_boards()
    {
        using var host = new SourceTestHost(new FixtureHandler("fake-ats", "ok.json"));
        using var cancellation = new CancellationTokenSource();

        Func<Task> search = async () =>
        {
            await foreach (JobPosting _ in host.Source<FakeAtsSource>().SearchAsync(Boards("acme", "beta"), cancellation.Token))
            {
                await cancellation.CancelAsync();
            }
        };

        await search.Should().ThrowAsync<OperationCanceledException>();
        host.Handler.Calls.Should().Be(1, "el segundo tablero no se pide después de cancelar");
    }

    [Fact]
    public async Task SRC_010_repeated_or_empty_boards_are_requested_once()
    {
        using var host = new SourceTestHost(new FixtureHandler("fake-ats", "ok.json"));

        List<JobPosting> postings = await SourceTestHost.CollectAsync(
            host.Source<FakeAtsSource>(), Boards("acme", " acme ", "", "  "), TestContext.Current.CancellationToken);

        postings.Should().HaveCount(2);
        host.Handler.Requests.Select(r => r.RequestUri!.AbsolutePath).Should().Equal("/boards/acme/jobs");
    }

    private static SourceQuery Boards(params string[] boards) =>
        SourceQuery.Empty with { Settings = JsonSerializer.SerializeToElement(new { boards }) };
}
