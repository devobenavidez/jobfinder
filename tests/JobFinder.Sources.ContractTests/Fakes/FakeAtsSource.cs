using System.Text.Json.Serialization;
using JobFinder.Sources.Abstractions;
using JobFinder.Sources.Infrastructure;

namespace JobFinder.Sources.ContractTests.Fakes;

/// <summary>Fuente ATS de prueba: un tablero por empresa, como Greenhouse.</summary>
public sealed class FakeAtsSource(SourceDependencies dependencies) : AtsSource<FakeAtsSettings, FakeAtsResponse>(dependencies)
{
    public override SourceDescriptor Descriptor { get; } = new(
        "fake-ats",
        "Fake ATS",
        SourceCapabilities.CompanyList,
        new RateLimitPolicy(60, TimeSpan.FromMinutes(1)),
        null,
        typeof(FakeAtsSettings),
        new CachePolicy(TimeSpan.FromMinutes(30), null));

    protected override HttpRequestMessage BuildRequest(string board, SourceQuery query) =>
        new(HttpMethod.Get, new Uri($"https://fake-ats.test/boards/{Uri.EscapeDataString(board)}/jobs?content=true"));

    protected override IEnumerable<JobPosting> Map(FakeAtsResponse response, string board) =>
        response.Jobs!.Select(job => new JobPosting(
            Descriptor.Id,
            job.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
            job.Title!,
            board,
            ApplyLinks.Choose(job.AbsoluteUrl, null).Apply!,
            null,
            job.Content ?? string.Empty,
            WorkMode.Unknown,
            [],
            [],
            null,
            null,
            job.UpdatedAt,
            new Dictionary<string, string> { ["location"] = job.Location?.Name ?? string.Empty }));
}

public sealed record FakeAtsSettings(IReadOnlyList<string> Boards) : IHasCompanyBoards;

public sealed record FakeAtsResponse(IReadOnlyList<FakeAtsJob>? Jobs);

public sealed record FakeAtsJob(
    long Id,
    string? Title,
    [property: JsonPropertyName("absolute_url")] string? AbsoluteUrl,
    string? Content,
    FakeAtsLocation? Location,
    [property: JsonPropertyName("updated_at")] DateTimeOffset? UpdatedAt);

public sealed record FakeAtsLocation(string? Name);
