using JobFinder.Sources.Abstractions;
using JobFinder.Sources.Infrastructure;

namespace JobFinder.Sources.ContractTests.Fakes;

/// <summary>Fuente JSON de prueba: modela un agregador con página propia y enlace directo al ATS.</summary>
public sealed class FakeBoardSource(SourceDependencies dependencies) : JsonApiSource<FakeBoardResponse>(dependencies)
{
    public override SourceDescriptor Descriptor { get; } = new(
        "fake-board",
        "Fake Board",
        SourceCapabilities.Keyword | SourceCapabilities.Salary,
        new RateLimitPolicy(4, TimeSpan.FromDays(1)),
        new Attribution("Ofertas de Fake Board", new Uri("https://fake-board.test")),
        null,
        new CachePolicy(TimeSpan.FromHours(6), TimeSpan.FromHours(24)));

    protected override HttpRequestMessage BuildRequest(SourceQuery query) =>
        new(HttpMethod.Get, new Uri($"https://fake-board.test/api/jobs?q={Uri.EscapeDataString(string.Join(' ', query.Keywords))}"));

    protected override IEnumerable<JobPosting> Map(FakeBoardResponse response) =>
        response.Jobs!.Select(job =>
        {
            if (job is null)
            {
                return null!; // simula un adaptador con un error: la base debe descartarla (SRC-008)
            }

            (Uri? apply, Uri? detail) = ApplyLinks.Choose(job.ApplyUrl, job.Url);
            return new JobPosting(
                Descriptor.Id,
                job.Id!,
                job.Title!,
                job.Company!,
                apply!,
                detail,
                job.Description ?? string.Empty,
                job.Remote switch { true => WorkMode.Remote, false => WorkMode.Onsite, null => WorkMode.Unknown },
                job.Countries ?? [],
                job.Regions ?? [],
                job.SalaryMin is null && job.SalaryMax is null ? null : new SalaryRange(job.SalaryMin, job.SalaryMax, job.Currency, SalaryPeriod.Year),
                null,
                job.PublishedAt,
                new Dictionary<string, string>());
        });
}

public sealed record FakeBoardResponse(IReadOnlyList<FakeBoardJob?>? Jobs);

public sealed record FakeBoardJob(
    string? Id,
    string? Title,
    string? Company,
    string? Url,
    string? ApplyUrl,
    string? Description,
    bool? Remote,
    IReadOnlyList<string>? Countries,
    IReadOnlyList<string>? Regions,
    decimal? SalaryMin,
    decimal? SalaryMax,
    string? Currency,
    DateTimeOffset? PublishedAt);
