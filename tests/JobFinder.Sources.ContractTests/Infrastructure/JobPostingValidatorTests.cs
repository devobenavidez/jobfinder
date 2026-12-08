using JobFinder.Sources.Abstractions;
using JobFinder.Sources.Infrastructure;

namespace JobFinder.Sources.ContractTests.Infrastructure;

/// <summary>Normalización de la clase base: lo inconsistente o inverosímil queda desconocido (SRC-001).</summary>
public sealed class JobPostingValidatorTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 6, 12, 0, 0, TimeSpan.Zero);

    private static readonly JobPosting Valid = new(
        "test", "id-1", "Title", "Company", new Uri("https://apply.test/1"), null, "Text",
        WorkMode.Unknown, [], [], null, null, null, new Dictionary<string, string>());

    [Theory]
    [InlineData(90000, 60000)]
    [InlineData(-1, 60000)]
    [InlineData(null, -5)]
    public void SRC_001_inconsistent_salary_is_unknown(int? min, int? max)
    {
        JobPosting posting = Normalize(Valid with { Salary = new SalaryRange(min, max, "USD", SalaryPeriod.Year) });

        posting.Salary.Should().BeNull();
    }

    [Theory]
    [InlineData("usd", "USD")]
    [InlineData(" eur ", "EUR")]
    [InlineData("US$", null)]
    [InlineData("dollars", null)]
    public void SRC_001_currency_is_iso_code_or_unknown(string currency, string? expected)
    {
        JobPosting posting = Normalize(Valid with { Salary = new SalaryRange(1000, 2000, currency, SalaryPeriod.Month) });

        posting.Salary.Should().Be(new SalaryRange(1000, 2000, expected, SalaryPeriod.Month));
    }

    [Fact]
    public void SRC_015_expiry_before_publication_is_dropped()
    {
        JobPosting posting = Normalize(Valid with { PublishedAt = Now.AddDays(-2), ExpiresAt = Now.AddDays(-3) });

        posting.ExpiresAt.Should().BeNull("un vencimiento anterior a la publicación es inverosímil (SRC-001)");
    }

    [Fact]
    public void SRC_015_consistent_expiry_is_kept()
    {
        JobPosting posting = Normalize(Valid with { PublishedAt = Now.AddDays(-2), ExpiresAt = Now.AddDays(20) });

        posting.ExpiresAt.Should().Be(Now.AddDays(20));
    }

    [Fact]
    public void SRC_001_consistent_salary_is_kept()
    {
        JobPosting posting = Normalize(Valid with { Salary = new SalaryRange(60000, 60000, "USD", SalaryPeriod.Year) });

        posting.Salary.Should().Be(new SalaryRange(60000, 60000, "USD", SalaryPeriod.Year));
    }

    [Theory]
    [InlineData("0001-01-01T00:00:00Z")]
    [InlineData("1970-01-01T00:00:00Z")]
    [InlineData("2026-12-09T00:00:00Z")]
    public void SRC_001_implausible_published_at_is_unknown(string publishedAt)
    {
        JobPosting posting = Normalize(Valid with { PublishedAt = DateTimeOffset.Parse(publishedAt, System.Globalization.CultureInfo.InvariantCulture) });

        posting.PublishedAt.Should().BeNull();
    }

    [Theory]
    [InlineData("2026-12-01T10:00:00Z")]
    [InlineData("2026-12-07T06:00:00Z")]
    public void SRC_001_plausible_published_at_is_kept(string publishedAt)
    {
        DateTimeOffset value = DateTimeOffset.Parse(publishedAt, System.Globalization.CultureInfo.InvariantCulture);

        Normalize(Valid with { PublishedAt = value }).PublishedAt.Should().Be(value);
    }

    [Fact]
    public void SRC_001_undefined_enum_values_are_unknown()
    {
        JobPosting posting = Normalize(Valid with
        {
            Mode = (WorkMode)99,
            Seniority = (Seniority)7,
            Salary = new SalaryRange(1000, 2000, "USD", (SalaryPeriod)9),
        });

        posting.Mode.Should().Be(WorkMode.Unknown);
        posting.Seniority.Should().BeNull();
        posting.Salary!.Period.Should().Be(SalaryPeriod.Unknown);
    }

    [Fact]
    public void SRC_001_defined_enum_values_are_kept()
    {
        JobPosting posting = Normalize(Valid with { Mode = WorkMode.Hybrid, Seniority = Abstractions.Seniority.Senior });

        posting.Mode.Should().Be(WorkMode.Hybrid);
        posting.Seniority.Should().Be(Abstractions.Seniority.Senior);
    }

    [Fact]
    public void SRC_003_title_and_company_lose_html_tags()
    {
        JobPosting posting = Normalize(Valid with { Title = "<b>Senior</b> Dev", Company = "<span>Acme</span>" });

        posting.Title.Should().Be("Senior Dev");
        posting.Company.Should().Be("Acme");
    }

    [Theory]
    [InlineData("Frontend Dev (&lt;template&gt; expert) Remote", "Frontend Dev (<template> expert) Remote")]
    [InlineData("<b>Senior</b> Dev &lt;script&gt;x&lt;/script&gt;", "Senior Dev <script>x</script>")]
    public void SRC_003_escaped_tag_mention_in_title_is_kept(string title, string expected)
    {
        Normalize(Valid with { Title = title }).Title.Should().Be(expected);
    }

    [Fact]
    public void SRC_003_title_and_company_entities_are_decoded()
    {
        JobPosting posting = Normalize(Valid with { Title = "R&amp;D   Engineer", Company = " Smith &amp; Sons " });

        posting.Title.Should().Be("R&D Engineer");
        posting.Company.Should().Be("Smith & Sons");
    }

    [Fact]
    public void SRC_003_title_made_only_of_entities_and_spaces_is_rejected()
    {
        (JobPosting? posting, string? rejection, _) = JobPostingValidator.Normalize(Valid with { Title = "&nbsp;" }, "test", Now);

        posting.Should().BeNull();
        rejection.Should().Be("sin título");
    }

    private static JobPosting Normalize(JobPosting posting)
    {
        (JobPosting? normalized, string? rejection, _) = JobPostingValidator.Normalize(posting, "test", Now);
        rejection.Should().BeNull();
        return normalized!;
    }
}
