using JobFinder.Modules.Profiles.Definition;
using JobFinder.Sources.Abstractions;

namespace JobFinder.Modules.Jobs.Matching;

/// <summary>Por qué se descartó una oferta (JOB-015).</summary>
public enum DiscardReason
{
    NoKeyword,
    ExcludedTerm,
    TooOld,
    WorkMode,
    Seniority,
    Salary,
}

/// <summary>
/// Filtros del perfil (JOB-015, reemplaza a JOB-005): si la oferta dice algo que choca con el perfil, se descarta; si no
/// lo dice, se queda. El idioma no filtra: la oferta no lo trae.
/// </summary>
public static class PostingFilter
{
    /// <returns><c>null</c> si la oferta pasa; si no, el primer motivo de descarte.</returns>
    public static DiscardReason? Check(JobPosting posting, ProfileDefinition profile, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(posting);
        ArgumentNullException.ThrowIfNull(profile);
        string text = posting.Title + "\n" + posting.DescriptionText;

        // JOB-015 (de TD-012): con palabras clave, al menos una; los términos de título solo suman puntaje.
        // Sin palabras clave, el término de título es lo que filtra.
        IReadOnlyList<string> required = profile.Keywords.Count > 0 ? profile.Keywords : profile.TitleTerms;
        if (!required.Any(term => TextMatch.Contains(text, term)))
        {
            return DiscardReason.NoKeyword;
        }

        if (profile.ExcludedTerms.Any(term => TextMatch.Contains(text, term)))
        {
            return DiscardReason.ExcludedTerm;
        }

        if (profile.PublishedWithinDays is int days && posting.PublishedAt is { } published && published < now.AddDays(-days))
        {
            return DiscardReason.TooOld;
        }

        if (profile.WorkModes.Count > 0 && posting.Mode != WorkMode.Unknown && !profile.WorkModes.Contains(posting.Mode))
        {
            return DiscardReason.WorkMode;
        }

        if (profile.Seniorities.Count > 0 && posting.Seniority is { } seniority && !profile.Seniorities.Contains(seniority))
        {
            return DiscardReason.Seniority;
        }

        if (profile.MinSalary is { } min && Salaries.MaxPerYear(posting.Salary, min.Currency) is { } max
            && Salaries.PerYear(min.Amount, min.Period) is { } wanted && max < wanted)
        {
            return DiscardReason.Salary;
        }

        return null;
    }
}

/// <summary>Salarios llevados a año para comparar (mes ×12, hora ×2080); sin conversión de moneda.</summary>
internal static class Salaries
{
    public static decimal? PerYear(decimal amount, SalaryPeriod period) => period switch
    {
        SalaryPeriod.Year => amount,
        SalaryPeriod.Month => amount * 12,
        SalaryPeriod.Hour => amount * 2080,
        _ => null,
    };

    /// <summary>Máximo anual de la oferta si está en <paramref name="currency"/> y tiene máximo y periodo.</summary>
    public static decimal? MaxPerYear(SalaryRange? salary, string currency) =>
        salary is { Max: { } max, Currency: { } c } && string.Equals(c, currency, StringComparison.OrdinalIgnoreCase)
            ? PerYear(max, salary.Period)
            : null;
}
