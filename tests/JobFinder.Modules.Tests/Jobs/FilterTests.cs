using JobFinder.Modules.Jobs.Matching;
using JobFinder.Modules.Profiles.Definition;
using JobFinder.Sources.Abstractions;
using static JobFinder.Modules.Tests.Jobs.JobTestData;

namespace JobFinder.Modules.Tests.Jobs;

public sealed class FilterTests
{
    [Fact]
    public void JOB_015_with_keywords_a_title_term_alone_is_not_enough()
    {
        ProfileDefinition profile = Profile() with { Keywords = ["Angular"], TitleTerms = ["Senior"] };

        PostingFilter.Check(Posting(title: "Frontend Developer", description: "Angular 20"), profile, Now).Should().BeNull();
        PostingFilter.Check(Posting(title: "Senior Angular Developer", description: "UI"), profile, Now).Should().BeNull();
        PostingFilter.Check(Posting(title: "Senior Backend Developer", description: "Go and Rust"), profile, Now)
            .Should().Be(DiscardReason.NoKeyword, "con palabras clave en el perfil, 'Senior' solo no basta (TD-012)");
    }

    [Fact]
    public void JOB_015_without_keywords_a_title_term_is_required()
    {
        ProfileDefinition profile = Profile() with { Keywords = [], TitleTerms = ["Architect"] };

        PostingFilter.Check(Posting(title: "Software Architect", description: "Go"), profile, Now).Should().BeNull();
        PostingFilter.Check(Posting(title: "Backend Developer", description: "Go and Rust"), profile, Now)
            .Should().Be(DiscardReason.NoKeyword);
    }

    [Fact]
    public void JOB_015_excluded_terms_discard()
    {
        ProfileDefinition profile = Profile() with { ExcludedTerms = ["PHP"] };

        PostingFilter.Check(Posting(description: ".NET and PHP legacy"), profile, Now).Should().Be(DiscardReason.ExcludedTerm);
        PostingFilter.Check(Posting(title: "Senior .NET (PHP)"), profile, Now).Should().Be(DiscardReason.ExcludedTerm);
        PostingFilter.Check(Posting(description: ".NET and PHPUnit-like tools"), profile, Now)
            .Should().BeNull("palabra completa: PHPUnit no es PHP");
    }

    [Fact]
    public void JOB_015_stated_mismatch_discards_unknown_keeps()
    {
        ProfileDefinition profile = Profile() with
        {
            WorkModes = [WorkMode.Remote],
            Seniorities = [Seniority.Senior],
            PublishedWithinDays = 7,
        };

        PostingFilter.Check(Posting(), profile, Now).Should().BeNull("lo que la oferta no dice no la descarta");
        PostingFilter.Check(Posting() with { Mode = WorkMode.Onsite }, profile, Now).Should().Be(DiscardReason.WorkMode);
        PostingFilter.Check(Posting() with { Mode = WorkMode.Remote }, profile, Now).Should().BeNull();
        PostingFilter.Check(Posting() with { Seniority = Seniority.Junior }, profile, Now).Should().Be(DiscardReason.Seniority);
        PostingFilter.Check(Posting() with { Seniority = Seniority.Senior }, profile, Now).Should().BeNull();
        PostingFilter.Check(Posting() with { PublishedAt = Now.AddDays(-8) }, profile, Now).Should().Be(DiscardReason.TooOld);
        PostingFilter.Check(Posting() with { PublishedAt = Now.AddDays(-6) }, profile, Now).Should().BeNull();
    }

    [Fact]
    public void JOB_015_salary_compares_same_currency_by_year()
    {
        ProfileDefinition profile = Profile() with
        {
            MinSalary = new MinSalary { Amount = 60_000, Currency = "USD", Period = SalaryPeriod.Year },
        };

        PostingFilter.Check(Posting() with { Salary = new SalaryRange(3000, 4000, "USD", SalaryPeriod.Month) }, profile, Now)
            .Should().Be(DiscardReason.Salary, "4.000 al mes son 48.000 al año");
        PostingFilter.Check(Posting() with { Salary = new SalaryRange(4000, 5500, "USD", SalaryPeriod.Month) }, profile, Now)
            .Should().BeNull("5.500 al mes son 66.000 al año");
        PostingFilter.Check(Posting() with { Salary = new SalaryRange(20, 25, "USD", SalaryPeriod.Hour) }, profile, Now)
            .Should().Be(DiscardReason.Salary, "25 por hora son 52.000 al año");
        PostingFilter.Check(Posting() with { Salary = new SalaryRange(1000, 2000, "EUR", SalaryPeriod.Month) }, profile, Now)
            .Should().BeNull("en otra moneda no se compara");
        PostingFilter.Check(Posting() with { Salary = new SalaryRange(1000, null, "USD", SalaryPeriod.Month) }, profile, Now)
            .Should().BeNull("sin máximo no se sabe si llega");
        PostingFilter.Check(Posting() with { Salary = new SalaryRange(1000, 2000, "USD", SalaryPeriod.Unknown) }, profile, Now)
            .Should().BeNull("sin periodo no se compara");
    }

    [Fact]
    public void JOB_015_language_does_not_filter()
    {
        ProfileDefinition profile = Profile() with { Languages = ["es"] };

        PostingFilter.Check(Posting(description: "We build APIs with .NET, in English."), profile, Now).Should().BeNull();
    }
}
