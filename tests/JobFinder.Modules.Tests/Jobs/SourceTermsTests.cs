using JobFinder.Modules.Jobs;
using JobFinder.Sources.Abstractions;

namespace JobFinder.Modules.Tests.Jobs;

public sealed class SourceTermsTests
{
    private static SourceDescriptor Source(TimeSpan? maxAge) =>
        new("x", "X", SourceCapabilities.Keyword, new RateLimitPolicy(1, TimeSpan.FromHours(1)), null, null, new CachePolicy(TimeSpan.FromHours(1), maxAge));

    [Fact]
    public void JOB_011_unknown_source_max_age_has_a_fixed_floor()
    {
        SourceTerms.UnknownSourceMaxAge([Source(null)]).Should().Be(TimeSpan.FromHours(24), "aunque ya no quede ninguna fuente con MaxAge");
        SourceTerms.UnknownSourceMaxAge([]).Should().Be(TimeSpan.FromHours(24));
        SourceTerms.UnknownSourceMaxAge([Source(TimeSpan.FromHours(6)), Source(TimeSpan.FromHours(24))]).Should().Be(TimeSpan.FromHours(6));
    }
}
