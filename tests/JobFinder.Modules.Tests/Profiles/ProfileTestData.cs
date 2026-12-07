using JobFinder.Modules.Profiles.Definition;
using JobFinder.Sources.Abstractions;

namespace JobFinder.Modules.Tests.Profiles;

/// <summary>Definiciones y fuentes de prueba para los tests de perfiles.</summary>
internal static class ProfileTestData
{
    public static ProfileDefinition Valid(string name = ".NET backend remoto") => new()
    {
        Name = name,
        CvLabel = "CV-2026-dotnet-v3",
        Keywords = [".net", "c#"],
        TitleTerms = ["Senior"],
        ExcludedTerms = ["php"],
        Languages = ["es", "en"],
        PublishedWithinDays = 14,
        ResidenceCountry = "CO",
        AcceptedRegions = [Regions.Latam, Regions.Worldwide],
        WorkModes = [WorkMode.Remote],
        Seniorities = [Seniority.Senior, Seniority.Lead],
        MinSalary = new MinSalary { Amount = 4000, Currency = "USD", Period = SalaryPeriod.Month },
        Sources = ["himalayas", "getonbrd"],
        StaleAfterDays = 21,
    };

    public static ProfileDefinitionValidator Validator() => new([new FakeSource("himalayas"), new FakeSource("getonbrd")]);

    private sealed class FakeSource(string id) : IJobSource
    {
        public SourceDescriptor Descriptor { get; } = new(id, id, SourceCapabilities.Keyword, new RateLimitPolicy(1, TimeSpan.FromHours(1)), null, null, new CachePolicy(TimeSpan.FromHours(1), null));

        public IAsyncEnumerable<JobPosting> SearchAsync(SourceQuery query, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}
