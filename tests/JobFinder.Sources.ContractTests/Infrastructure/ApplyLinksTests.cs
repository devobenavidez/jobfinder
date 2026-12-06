using JobFinder.Sources.Infrastructure;

namespace JobFinder.Sources.ContractTests.Infrastructure;

public sealed class ApplyLinksTests
{
    [Fact]
    public void SRC_002_direct_ats_url_wins_over_board_page()
    {
        (Uri? apply, Uri? detail) = ApplyLinks.Choose("https://boards.greenhouse.io/acme/jobs/1", "https://board.test/jobs/1");

        apply.Should().Be(new Uri("https://boards.greenhouse.io/acme/jobs/1"));
        detail.Should().Be(new Uri("https://board.test/jobs/1"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("/relative/apply")]
    public void SRC_002_without_direct_ats_the_board_page_is_the_apply_url(string? direct)
    {
        (Uri? apply, Uri? detail) = ApplyLinks.Choose(direct, "https://board.test/jobs/1");

        apply.Should().Be(new Uri("https://board.test/jobs/1"));
        detail.Should().BeNull();
    }

    [Fact]
    public void SRC_002_https_board_page_wins_over_http_direct_ats()
    {
        (Uri? apply, Uri? detail) = ApplyLinks.Choose("http://boards.ats.test/acme/jobs/1", "https://board.test/jobs/1");

        apply.Should().Be(new Uri("https://board.test/jobs/1"), "una URL http se descartaría y con ella la oferta");
        detail.Should().Be(new Uri("http://boards.ats.test/acme/jobs/1"));
    }
}
