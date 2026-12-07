using JobFinder.Modules.Profiles.Definition;
using JobFinder.Sources.Abstractions;

namespace JobFinder.Modules.Tests.Jobs;

internal static class JobTestData
{
    public static readonly DateTimeOffset Now = new(2026, 12, 6, 12, 0, 0, TimeSpan.Zero);

    /// <summary>Oferta que no dice nada opcional (SRC-001): sin ubicación, modalidad, seniority, salario ni fecha.</summary>
    public static JobPosting Posting(
        string title = "Senior .NET Developer",
        string company = "Acme",
        string description = "We build APIs with .NET and Angular.",
        string source = "himalayas",
        string? id = null,
        string? applyUrl = null) =>
        new(source, id ?? Guid.NewGuid().ToString("N"), title, company,
            new Uri(applyUrl ?? $"https://{source}.test/jobs/{id ?? "x"}"), null, description,
            WorkMode.Unknown, [], [], null, null, null, new Dictionary<string, string>());

    public static ProfileDefinition Profile() => new()
    {
        Name = ".NET",
        Keywords = [".NET", "Angular", "Azure"],
        TitleTerms = ["Senior"],
        ResidenceCountry = "CO",
    };
}
