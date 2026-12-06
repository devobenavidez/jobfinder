using JobFinder.Sources.Abstractions;
using JobFinder.Sources.ContractTests.Contract;
using JobFinder.Sources.ContractTests.Fakes;
using JobFinder.Sources.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace JobFinder.Sources.ContractTests.Infrastructure;

public sealed class SourcesOptionsTests
{
    [Fact]
    public async Task SRC_011_requests_use_generic_user_agent()
    {
        using var host = new SourceTestHost(new FixtureHandler("fake-board", "ok.json"));

        await SourceTestHost.CollectAsync(host.Source<FakeBoardSource>(), SourceQuery.Empty, TestContext.Current.CancellationToken);

        string userAgent = host.Handler.Requests.Single().Headers.UserAgent.ToString();
        userAgent.Should().Be("JobFinder/0.1", "sin URL, usuario ni correo que identifique a quien lo usa");
    }

    [Theory]
    [InlineData("JobFinder/0.1 (contacto: alguien@example.com)")]
    [InlineData(" ")]
    [InlineData("JobFinder/0.1 (+https://github.com/someone/jobfinder)")]
    [InlineData("JobFinder/0.1 (+www.someone.dev)")]
    [InlineData("JobFinder (+someone.dev)")]
    [InlineData("someone.dev/1.0")]
    [InlineData("JobFinder/0.1\n")]
    [InlineData("JobFinder/0.1.someone.github.io")]
    public void SRC_011_user_agent_with_personal_data_fails_on_start(string userAgent)
    {
        using var host = new SourceTestHost(
            new FixtureHandler("fake-board", "ok.json"),
            new Dictionary<string, string?> { ["Sources:UserAgent"] = userAgent });

        Action start = () => host.Services.GetRequiredService<IStartupValidator>().Validate();

        start.Should().Throw<OptionsValidationException>().WithMessage("*Sources:UserAgent*");
    }

    [Fact]
    public async Task SRC_011_adapter_cannot_override_user_agent()
    {
        using var host = new SourceTestHost(new FixtureHandler("fake-board", "ok.json"));
        using HttpRequestMessage request = SourceRequestFor("fake-board");
        request.Headers.TryAddWithoutValidation("User-Agent", "Mozilla/5.0 (alguien@example.com)");

        using HttpResponseMessage _ = await Client(host).SendAsync(request, TestContext.Current.CancellationToken);

        host.Handler.Requests.Single().Headers.UserAgent.ToString().Should().Be("JobFinder/0.1");
    }

    [Fact]
    public async Task SRC_010_request_without_source_is_rejected()
    {
        using var host = new SourceTestHost(new FixtureHandler("fake-board", "ok.json"));
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("https://fake-board.test/api/jobs"));

        Func<Task> send = () => Client(host).SendAsync(request, TestContext.Current.CancellationToken);

        await send.Should().ThrowAsync<InvalidOperationException>().WithMessage("*fuente*");
        host.Handler.Calls.Should().Be(0, "sin fuente no hay límite que aplicar");
    }

    [Theory]
    [InlineData("JobFinder/0.1")]
    [InlineData("JobFinder/0.2-beta dotnet/10.0")]
    public void SRC_011_generic_product_tokens_are_valid(string userAgent)
    {
        using var host = new SourceTestHost(
            new FixtureHandler("fake-board", "ok.json"),
            new Dictionary<string, string?> { ["Sources:UserAgent"] = userAgent });

        Action start = () => host.Services.GetRequiredService<IStartupValidator>().Validate();

        start.Should().NotThrow();
    }

    private static HttpClient Client(SourceTestHost host) =>
        host.Services.GetRequiredService<IHttpClientFactory>().CreateClient(SourceRequest.HttpClientName);

    private static HttpRequestMessage SourceRequestFor(string sourceId)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, new Uri($"https://{sourceId}.test/api/jobs"));
        request.Options.Set(SourceRequest.SourceId, sourceId);
        request.Options.Set(SourceRequest.RateLimit, new RateLimitPolicy(4, TimeSpan.FromDays(1)));
        return request;
    }
}
