using JobFinder.Sources.Abstractions;

namespace JobFinder.Modules.Jobs.Matching;

/// <summary>Resultado de la elegibilidad por país y región.</summary>
public enum EligibilityStatus
{
    /// <summary>La oferta nombra al usuario (país, región aceptada o mundo).</summary>
    Confirmed,

    /// <summary>La oferta no dice países ni regiones (JOB-004): se muestra marcada.</summary>
    Unconfirmed,

    /// <summary>La oferta nombra lugares y ninguno incluye al usuario: no se muestra.</summary>
    NotEligible,
}

/// <summary>Elegibilidad de una oferta para un país de residencia (JOB-002, JOB-003, JOB-004).</summary>
public static class Eligibility
{
    /// <param name="posting">Oferta tal como la entregó la fuente.</param>
    /// <param name="residenceCountry">País de residencia del perfil (ISO alfa-2).</param>
    /// <param name="acceptedRegions">Regiones aceptadas del perfil; vacías no restringen.</param>
    public static EligibilityStatus Evaluate(JobPosting posting, string residenceCountry, IReadOnlyCollection<string> acceptedRegions)
    {
        ArgumentNullException.ThrowIfNull(posting);
        ArgumentNullException.ThrowIfNull(acceptedRegions);
        if (posting.AllowedCountries.Count == 0 && posting.AllowedRegions.Count == 0)
        {
            return EligibilityStatus.Unconfirmed;
        }

        if (posting.AllowedCountries.Contains(residenceCountry, StringComparer.Ordinal))
        {
            return EligibilityStatus.Confirmed;
        }

        bool restricted = acceptedRegions.Count > 0;
        bool regionFits = posting.AllowedRegions.Any(region =>
            RegionMembership.Contains(region, residenceCountry)
            && (!restricted || acceptedRegions.Contains(region, StringComparer.Ordinal)));
        return regionFits ? EligibilityStatus.Confirmed : EligibilityStatus.NotEligible;
    }
}
