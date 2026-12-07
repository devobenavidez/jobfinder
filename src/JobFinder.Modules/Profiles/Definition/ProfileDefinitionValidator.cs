using FluentValidation;
using JobFinder.Sources.Abstractions;

namespace JobFinder.Modules.Profiles.Definition;

/// <summary>
/// Reglas PRF-001 y PRF-002 sobre una definición ya normalizada (<see cref="ProfileDefinitions.Normalize"/>).
/// Lo que el JSON Schema no puede expresar —que la fuente exista— solo se valida aquí (ADR-008).
/// </summary>
public sealed class ProfileDefinitionValidator : AbstractValidator<ProfileDefinition>
{
    public ProfileDefinitionValidator(IEnumerable<IJobSource> sources)
    {
        ArgumentNullException.ThrowIfNull(sources);
        HashSet<string> sourceIds = [.. sources.Select(s => s.Descriptor.Id)];

        RuleFor(d => d.SchemaVersion)
            .Equal(ProfileDefinition.CurrentSchemaVersion)
            .WithMessage(d => $"La versión de esquema {d.SchemaVersion} no está soportada; la vigente es {ProfileDefinition.CurrentSchemaVersion}.");

        // PRF-001: nombre, al menos una palabra clave o término de título, y país de residencia.
        RuleFor(d => d.Name)
            .NotEmpty().WithMessage("Indica un nombre para el perfil.")
            .MaximumLength(ProfileLimits.TextLength).WithMessage($"El nombre admite hasta {ProfileLimits.TextLength} caracteres.");
        RuleFor(d => d.Keywords)
            .Must((d, keywords) => keywords.Count > 0 || d.TitleTerms.Count > 0)
            .WithMessage("Indica al menos una palabra clave o un término de título.");
        RuleFor(d => d.ResidenceCountry)
            .NotEmpty().WithMessage("Indica tu país de residencia.")
            .Must(CountryCodes.IsValid).When(d => !string.IsNullOrEmpty(d.ResidenceCountry), ApplyConditionTo.CurrentValidator)
            .WithMessage(d => $"\"{d.ResidenceCountry}\" no es un código de país ISO 3166-1 alfa-2 (por ejemplo \"CO\").");

        // PRF-002: valores cerrados y rangos.
        RuleFor(d => d.CvLabel)
            .MaximumLength(ProfileLimits.TextLength).WithMessage($"La etiqueta del CV admite hasta {ProfileLimits.TextLength} caracteres.");
        RuleForEach(d => d.Keywords).MaximumLength(ProfileLimits.TextLength).WithMessage(Long);
        RuleForEach(d => d.TitleTerms).MaximumLength(ProfileLimits.TextLength).WithMessage(Long);
        RuleForEach(d => d.ExcludedTerms).MaximumLength(ProfileLimits.TextLength).WithMessage(Long);
        RuleForEach(d => d.Languages)
            .Matches(ProfileLimits.LanguagePattern)
            .WithMessage((_, language) => $"\"{language}\" no es un idioma ISO 639-1 de dos letras (por ejemplo \"es\").");
        RuleForEach(d => d.AcceptedRegions)
            .Must(Regions.IsKnown)
            .WithMessage((_, region) => $"\"{region}\" no es una región conocida ({string.Join(", ", Regions.All.Order(StringComparer.Ordinal))}).");
        RuleForEach(d => d.WorkModes)
            .Must(mode => mode != WorkMode.Unknown && Enum.IsDefined(mode))
            .WithMessage("Modalidad no válida: usa Remote, Hybrid u Onsite.");
        RuleForEach(d => d.Seniorities)
            .Must(Enum.IsDefined)
            .WithMessage("Seniority no válida.");
        RuleForEach(d => d.Sources)
            .Must(sourceIds.Contains)
            .WithMessage((_, source) => $"La fuente \"{source}\" no existe en Selrole.");
        RuleFor(d => d.PublishedWithinDays)
            .GreaterThan(0).When(d => d.PublishedWithinDays is not null)
            .WithMessage("La ventana de publicación debe ser de al menos 1 día.");
        RuleFor(d => d.StaleAfterDays)
            .GreaterThan(0).WithMessage("Los días para \"sin respuesta\" deben ser al menos 1.");
        RuleFor(d => d.MinSalary!).ChildRules(salary =>
        {
            salary.RuleFor(s => s.Amount).GreaterThan(0).WithMessage("El salario mínimo debe ser mayor que cero.");
            salary.RuleFor(s => s.Currency)
                .Matches(ProfileLimits.CurrencyPattern)
                .WithMessage("Indica la moneda del salario como código ISO 4217 (por ejemplo \"USD\").");
            salary.RuleFor(s => s.Period)
                .Must(period => period != SalaryPeriod.Unknown && Enum.IsDefined(period))
                .WithMessage("Indica el periodo del salario: Hour, Month o Year.");
        }).When(d => d.MinSalary is not null);
    }

    private static string Long(ProfileDefinition definition, string term) =>
        $"\"{term}\" supera los {ProfileLimits.TextLength} caracteres.";
}
