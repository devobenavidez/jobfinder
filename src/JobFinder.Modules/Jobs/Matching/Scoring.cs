using JobFinder.Modules.Profiles.Definition;
using JobFinder.Sources.Abstractions;

namespace JobFinder.Modules.Jobs.Matching;

/// <summary>Un factor del puntaje: qué sumó y por qué (JOB-006).</summary>
/// <param name="Key">Identificador estable del factor.</param>
/// <param name="Points">Puntos enteros que aporta.</param>
/// <param name="Detail">Explicación para el usuario.</param>
public sealed record ScoreFactor(string Key, int Points, string Detail);

/// <summary>Puntaje de 0 a 100 con su explicación: la suma de los factores.</summary>
public sealed record Score(int Total, IReadOnlyList<ScoreFactor> Factors);

/// <summary>
/// Puntaje explicable y determinista (JOB-006). Pesos: términos de título 30, palabras clave en el
/// título 20 y en la descripción 20, elegibilidad confirmada 10, modalidad 5, seniority 5, salario 5,
/// recencia 5. Sin términos de título, sus 30 se reparten entre las palabras clave, y al revés.
/// </summary>
public static class Scoring
{
    private const int TitleTermsWeight = 30;
    private const int KeywordsTitleWeight = 20;
    private const int KeywordsDescriptionWeight = 20;
    private const int RecencyDays = 14;

    public static Score Calculate(JobPosting posting, ProfileDefinition profile, EligibilityStatus eligibility, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(posting);
        ArgumentNullException.ThrowIfNull(profile);

        bool hasTerms = profile.TitleTerms.Count > 0;
        bool hasKeywords = profile.Keywords.Count > 0;
        decimal titleTermsWeight = hasTerms ? TitleTermsWeight + (hasKeywords ? 0 : KeywordsTitleWeight + KeywordsDescriptionWeight) : 0;
        decimal keywordsTitleWeight = hasKeywords ? KeywordsTitleWeight + (hasTerms ? 0 : TitleTermsWeight / 2m) : 0;
        decimal keywordsDescriptionWeight = hasKeywords ? KeywordsDescriptionWeight + (hasTerms ? 0 : TitleTermsWeight / 2m) : 0;

        IReadOnlyList<string> termsInTitle = TextMatch.Found(posting.Title, profile.TitleTerms);
        IReadOnlyList<string> keywordsInTitle = TextMatch.Found(posting.Title, profile.Keywords);
        IReadOnlyList<string> keywordsInDescription = TextMatch.Found(posting.DescriptionText, profile.Keywords);

        var factors = new List<ScoreFactor>();
        if (hasTerms)
        {
            factors.Add(Proportion("title-terms", "Título contiene", termsInTitle, profile.TitleTerms.Count, titleTermsWeight));
        }

        if (hasKeywords)
        {
            factors.Add(Proportion("keywords-title", "Palabras clave en el título", keywordsInTitle, profile.Keywords.Count, keywordsTitleWeight));
            factors.Add(Proportion("keywords-description", "Palabras clave en la descripción", keywordsInDescription, profile.Keywords.Count, keywordsDescriptionWeight));
        }

        factors.Add(eligibility == EligibilityStatus.Confirmed
            ? new("eligibility", 10, "Elegibilidad confirmada")
            : new("eligibility", 0, "Elegibilidad sin confirmar"));

        bool modeFits = posting.Mode != WorkMode.Unknown && (profile.WorkModes.Count == 0 || profile.WorkModes.Contains(posting.Mode));
        factors.Add(modeFits
            ? new("work-mode", 5, $"Modalidad confirmada: {ModeLabel(posting.Mode)}")
            : new("work-mode", 0, "Modalidad sin confirmar"));

        bool seniorityFits = posting.Seniority is { } s && (profile.Seniorities.Count == 0 || profile.Seniorities.Contains(s));
        factors.Add(seniorityFits
            ? new("seniority", 5, $"Seniority confirmada: {SeniorityLabel(posting.Seniority!.Value)}")
            : new("seniority", 0, "Seniority sin confirmar"));

        bool salaryFits = profile.MinSalary is { } min
            && Salaries.MaxPerYear(posting.Salary, min.Currency) is { } max
            && Salaries.PerYear(min.Amount, min.Period) is { } wanted
            && max >= wanted;
        factors.Add(salaryFits
            ? new("salary", 5, $"Salario en {profile.MinSalary!.Currency} que llega al mínimo")
            : new("salary", 0, "Salario sin confirmar"));

        factors.Add(Recency(posting.PublishedAt, now));

        return new Score(factors.Sum(f => f.Points), factors);
    }

    private static ScoreFactor Proportion(string key, string label, IReadOnlyList<string> found, int total, decimal weight)
    {
        int points = (int)Math.Round(weight * found.Count / total, MidpointRounding.AwayFromZero);
        string which = found.Count > 0 ? string.Join(", ", found) : "ninguna";
        return new ScoreFactor(key, points, $"{label}: {which} ({found.Count} de {total})");
    }

    private static string ModeLabel(WorkMode mode) => mode switch
    {
        WorkMode.Remote => "Remoto",
        WorkMode.Hybrid => "Híbrido",
        WorkMode.Onsite => "Presencial",
        _ => "no indicada",
    };

    private static string SeniorityLabel(Seniority seniority) => seniority switch
    {
        Seniority.Intern => "Práctica",
        Seniority.Junior => "Junior",
        Seniority.Mid => "Semi senior",
        Seniority.Senior => "Senior",
        Seniority.Lead => "Lead",
        _ => seniority.ToString(),
    };

    /// <summary>5 si es de hoy, bajando a 0 a los 14 días; por días de calendario (UTC), así el mismo día da lo mismo.</summary>
    private static ScoreFactor Recency(DateTimeOffset? published, DateTimeOffset now)
    {
        if (published is null)
        {
            return new ScoreFactor("recency", 0, "Fecha de publicación desconocida");
        }

        int days = Math.Max(0, (now.UtcDateTime.Date - published.Value.UtcDateTime.Date).Days);
        int points = (int)Math.Round(5m * Math.Max(0, RecencyDays - days) / RecencyDays, MidpointRounding.AwayFromZero);
        return new ScoreFactor("recency", points, $"Publicada hace {days} días");
    }
}
