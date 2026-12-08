using JobFinder.Modules.Jobs.Matching;
using JobFinder.Modules.Profiles.Definition;
using JobFinder.Sources.Abstractions;
using static JobFinder.Modules.Tests.Jobs.JobTestData;

namespace JobFinder.Modules.Tests.Jobs;

public sealed class ScoringTests
{
    [Fact]
    public void JOB_006_score_explains_every_point()
    {
        ProfileDefinition profile = Profile() with
        {
            WorkModes = [WorkMode.Remote],
            MinSalary = new MinSalary { Amount = 4000, Currency = "USD", Period = SalaryPeriod.Month },
        };
        JobPosting posting = Posting(title: "Senior .NET Developer", description: "APIs with .NET and Angular") with
        {
            Mode = WorkMode.Remote,
            Seniority = Seniority.Senior,
            Salary = new SalaryRange(5000, 6000, "USD", SalaryPeriod.Month),
            PublishedAt = Now.AddHours(-2),
        };

        Score score = Scoring.Calculate(posting, profile, EligibilityStatus.Confirmed, Now);

        score.Factors.Sum(f => f.Points).Should().Be(score.Total);
        score.Factors.Should().BeEquivalentTo<ScoreFactor>([
            new("title-terms", 30, "Título contiene: Senior (1 de 1)"),
            new("keywords-title", 7, "Palabras clave en el título: .NET (1 de 3)"),
            new("keywords-description", 13, "Palabras clave en la descripción: .NET, Angular (2 de 3)"),
            new("eligibility", 10, "Elegibilidad confirmada"),
            new("work-mode", 5, "Modalidad confirmada: Remoto"),
            new("seniority", 5, "Seniority confirmada: Senior"),
            new("salary", 5, "Salario en USD que llega al mínimo"),
            new("recency", 5, "Publicada hace 0 días"),
        ]);
        score.Total.Should().Be(80);
    }

    [Theory]
    [InlineData(WorkMode.Remote, Seniority.Mid, "Modalidad confirmada: Remoto", "Seniority confirmada: Semi senior")]
    [InlineData(WorkMode.Hybrid, Seniority.Intern, "Modalidad confirmada: Híbrido", "Seniority confirmada: Práctica")]
    [InlineData(WorkMode.Onsite, Seniority.Lead, "Modalidad confirmada: Presencial", "Seniority confirmada: Lead")]
    public void JOB_006_factor_details_use_spanish_labels(WorkMode mode, Seniority seniority, string modeDetail, string seniorityDetail)
    {
        JobPosting posting = Posting() with { Mode = mode, Seniority = seniority };

        Score score = Scoring.Calculate(posting, Profile(), EligibilityStatus.Confirmed, Now);

        score.Factors.Single(f => f.Key == "work-mode").Detail.Should().Be(modeDetail);
        score.Factors.Single(f => f.Key == "seniority").Detail.Should().Be(seniorityDetail);
    }

    [Fact]
    public void JOB_006_unconfirmed_and_unknown_add_nothing()
    {
        Score score = Scoring.Calculate(Posting(title: "Developer", description: "Python"), Profile(), EligibilityStatus.Unconfirmed, Now);

        score.Total.Should().Be(0);
        score.Factors.Should().OnlyContain(f => f.Points == 0);
    }

    [Theory]
    [InlineData("Senior .NET Developer", ".NET", true)]
    [InlineData("ASP.NET Core Developer", ".NET", true)]
    [InlineData("internet company", ".NET", false)]
    [InlineData("Internet company", "net", false)]
    [InlineData("Java and Go", "Java", true)]
    [InlineData("JavaScript only", "Java", false)]
    [InlineData("ÁNGULAR y diseño", "angular", true)]
    [InlineData("C# backend", "C#", true)]
    [InlineData("Arquitecto de software", "arquitecto", true)]
    public void JOB_006_whole_word_accent_insensitive_match(string text, string term, bool expected)
    {
        TextMatch.Contains(text, term).Should().Be(expected);
    }

    [Fact]
    public void JOB_006_missing_title_terms_moves_weight_to_keywords()
    {
        ProfileDefinition onlyKeywords = Profile() with { TitleTerms = [], Keywords = [".NET"] };
        ProfileDefinition onlyTitleTerms = Profile() with { TitleTerms = ["Senior"], Keywords = [] };
        JobPosting posting = Posting(title: "Senior .NET Developer", description: ".NET");

        Scoring.Calculate(posting, onlyKeywords, EligibilityStatus.Unconfirmed, Now).Total.Should().Be(70);
        Scoring.Calculate(posting, onlyTitleTerms, EligibilityStatus.Unconfirmed, Now).Total.Should().Be(70);
    }

    [Fact]
    public void JOB_015_title_terms_still_add_score()
    {
        ProfileDefinition profile = Profile() with { Keywords = [".NET"], TitleTerms = ["Senior"] };

        int withTerm = Scoring.Calculate(Posting(title: "Senior .NET Developer", description: ".NET"), profile, EligibilityStatus.Unconfirmed, Now).Total;
        int withoutTerm = Scoring.Calculate(Posting(title: ".NET Developer", description: ".NET"), profile, EligibilityStatus.Unconfirmed, Now).Total;

        withTerm.Should().BeGreaterThan(withoutTerm, "el término de título ya no filtra, pero sigue sumando (JOB-015)");
    }

    [Fact]
    public void JOB_006_score_is_deterministic()
    {
        JobPosting posting = Posting() with { PublishedAt = Now.AddDays(-3), Mode = WorkMode.Remote };
        ProfileDefinition profile = Profile();

        Score first = Scoring.Calculate(posting, profile, EligibilityStatus.Confirmed, Now);
        Score later = Scoring.Calculate(posting, profile, EligibilityStatus.Confirmed, Now.AddHours(5));

        later.Should().BeEquivalentTo(first, "mismo día, misma oferta y mismo perfil dan el mismo puntaje");
        Scoring.Calculate(posting, profile, EligibilityStatus.Confirmed, Now.AddDays(14)).Total.Should().BeLessThan(first.Total);
    }
}
