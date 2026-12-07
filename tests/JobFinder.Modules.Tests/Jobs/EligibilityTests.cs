using JobFinder.Modules.Jobs.Matching;
using JobFinder.Sources.Abstractions;
using static JobFinder.Modules.Tests.Jobs.JobTestData;

namespace JobFinder.Modules.Tests.Jobs;

public sealed class EligibilityTests
{
    [Theory]
    [InlineData(new[] { "CO" }, new string[0])]
    [InlineData(new[] { "US", "CO" }, new string[0])]
    [InlineData(new string[0], new[] { "LATAM" })]
    [InlineData(new string[0], new[] { "AMERICAS" })]
    [InlineData(new string[0], new[] { "WORLDWIDE" })]
    [InlineData(new[] { "US" }, new[] { "LATAM" })]
    public void JOB_002_eligible_by_country_region_or_worldwide(string[] countries, string[] regions)
    {
        JobPosting posting = Posting() with { AllowedCountries = countries, AllowedRegions = regions };

        Eligibility.Evaluate(posting, "CO", []).Should().Be(EligibilityStatus.Confirmed);
    }

    [Theory]
    [InlineData(new[] { "US" }, new string[0])]
    [InlineData(new[] { "US", "CA" }, new string[0])]
    [InlineData(new string[0], new[] { "EUROPE" })]
    [InlineData(new string[0], new[] { "NORTH_AMERICA" })]
    [InlineData(new[] { "DE" }, new[] { "EMEA", "APAC" })]
    public void JOB_002_named_places_without_user_are_not_eligible(string[] countries, string[] regions)
    {
        JobPosting posting = Posting() with { AllowedCountries = countries, AllowedRegions = regions };

        Eligibility.Evaluate(posting, "CO", []).Should().Be(EligibilityStatus.NotEligible);
    }

    [Fact]
    public void JOB_002_region_membership_uses_known_country_codes()
    {
        RegionMembership.Countries.Should().AllSatisfy(pair =>
        {
            Regions.IsKnown(pair.Key).Should().BeTrue();
            pair.Value.Should().OnlyContain(code => CountryCodes.IsValid(code), $"{pair.Key} solo lista códigos ISO alfa-2");
        });
        RegionMembership.Contains(Regions.Latam, "CO").Should().BeTrue();
        RegionMembership.Contains(Regions.Americas, "CO").Should().BeTrue();
        RegionMembership.Contains(Regions.NorthAmerica, "CO").Should().BeFalse();
        RegionMembership.Contains(Regions.Emea, "DE").Should().BeTrue();
    }

    [Theory]
    [InlineData(new[] { "CO" }, new string[0], EligibilityStatus.Confirmed)]
    [InlineData(new[] { "CO", "MX" }, new string[0], EligibilityStatus.Confirmed)]
    [InlineData(new string[0], new[] { "LATAM" }, EligibilityStatus.Confirmed)]
    [InlineData(new string[0], new[] { "AMERICAS" }, EligibilityStatus.NotEligible)]
    [InlineData(new string[0], new[] { "NORTH_AMERICA" }, EligibilityStatus.NotEligible)]
    [InlineData(new string[0], new[] { "AMERICAS", "LATAM" }, EligibilityStatus.Confirmed)]
    public void JOB_003_accepted_regions_restrict(string[] countries, string[] regions, EligibilityStatus expected)
    {
        JobPosting posting = Posting() with { AllowedCountries = countries, AllowedRegions = regions };

        Eligibility.Evaluate(posting, "CO", [Regions.Latam]).Should().Be(expected);
    }

    [Fact]
    public void JOB_003_worldwide_only_when_accepted()
    {
        JobPosting worldwide = Posting() with { AllowedRegions = [Regions.Worldwide] };

        Eligibility.Evaluate(worldwide, "CO", [Regions.Latam]).Should().Be(EligibilityStatus.NotEligible);
        Eligibility.Evaluate(worldwide, "CO", [Regions.Latam, Regions.Worldwide]).Should().Be(EligibilityStatus.Confirmed);
    }

    [Fact]
    public void JOB_004_unknown_location_is_kept_unconfirmed()
    {
        Eligibility.Evaluate(Posting(), "CO", []).Should().Be(EligibilityStatus.Unconfirmed);
        Eligibility.Evaluate(Posting(), "CO", [Regions.Latam]).Should().Be(EligibilityStatus.Unconfirmed);
    }
}
