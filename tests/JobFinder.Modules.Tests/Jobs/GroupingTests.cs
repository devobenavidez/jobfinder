using JobFinder.Modules.Jobs.Matching;
using JobFinder.Sources.Abstractions;
using static JobFinder.Modules.Tests.Jobs.JobTestData;

namespace JobFinder.Modules.Tests.Jobs;

public sealed class GroupingTests
{
    [Fact]
    public void JOB_007_groups_by_normalized_apply_url()
    {
        JobPosting a = Posting(source: "himalayas", title: "Backend", company: "One", applyUrl: "https://Jobs.Acme.com/apply/42/?utm_source=himalayas");
        JobPosting b = Posting(source: "jobicy", title: "Other title", company: "Two", applyUrl: "https://jobs.acme.com/apply/42?ref=jobicy&utm_medium=x");

        JobGrouping.SameOffer(a, b).Should().BeTrue();
        JobGrouping.NormalizeUrl(a.ApplyUrl).Should().Be("https://jobs.acme.com/apply/42");
        JobGrouping.NormalizeUrl(new Uri("https://jobs.acme.com/apply?id=42&utm_campaign=y")).Should().Be("https://jobs.acme.com/apply?id=42");
    }

    [Fact]
    public void JOB_007_groups_by_company_and_title_within_14_days()
    {
        JobPosting a = Posting(source: "himalayas", title: "Senior .NET Developer", company: "Acme Inc.") with { PublishedAt = Now };
        JobPosting b = Posting(source: "jobicy", title: "senior .net developer!", company: "ACME") with { PublishedAt = Now.AddDays(-10) };
        JobPosting old = b with { PublishedAt = Now.AddDays(-20) };
        JobPosting undated = b with { PublishedAt = null };

        JobGrouping.SameOffer(a, b).Should().BeTrue();
        JobGrouping.SameOffer(a, old).Should().BeFalse("más de 14 días entre publicaciones: otra oferta");
        JobGrouping.SameOffer(a, undated).Should().BeTrue("si una no dice la fecha, alcanzan empresa y título");
        JobGrouping.CompanyTitleKey("Acme S.A.S.", "Desarrollador Señor").Should().Be(JobGrouping.CompanyTitleKey("acme", "desarrollador senor"));
    }

    [Fact]
    public void JOB_007_different_titles_stay_separate()
    {
        JobPosting a = Posting(source: "himalayas", title: "Sr. .NET Dev", company: "Acme");
        JobPosting b = Posting(source: "jobicy", title: "Senior .NET Developer", company: "Acme");
        JobPosting otherCompany = Posting(source: "jobicy", title: "Sr. .NET Dev", company: "Globex");

        JobGrouping.SameOffer(a, b).Should().BeFalse();
        JobGrouping.SameOffer(a, otherCompany).Should().BeFalse();
    }
}
