using FluentValidation;

namespace JobFinder.Modules.Applications;

/// <summary>Límites de texto, iguales a las columnas.</summary>
internal static class ApplicationLimits
{
    public const int TitleLength = 300;
    public const int UrlLength = 2000;
    public const int LabelLength = 200;
    public const int NoteLength = 4000;
    public const int DescriptionLength = 20000;
}

/// <summary>APP-002: título, empresa y fecha obligatorios; la fecha no puede ser futura.</summary>
internal sealed class ManualApplicationValidator : AbstractValidator<ManualApplicationRequest>
{
    public ManualApplicationValidator(TimeProvider clock)
    {
        RuleFor(r => r.Title).NotEmpty().WithMessage("Indica el título del cargo.")
            .MaximumLength(ApplicationLimits.TitleLength).WithMessage($"El título admite hasta {ApplicationLimits.TitleLength} caracteres.");
        RuleFor(r => r.Company).NotEmpty().WithMessage("Indica la empresa.")
            .MaximumLength(ApplicationLimits.TitleLength).WithMessage($"La empresa admite hasta {ApplicationLimits.TitleLength} caracteres.");
        RuleFor(r => r.AppliedOn).NotNull().WithMessage("Indica la fecha en que postulaste.")
            // La API no sabe la zona del usuario: tolera un día sobre la fecha UTC. La web limita a hoy local.
            .Must(d => d <= DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime.AddDays(1))).WithMessage("La fecha no puede ser posterior a hoy.");
        RuleFor(r => r.SourceName).MaximumLength(ApplicationLimits.LabelLength).WithMessage($"La fuente admite hasta {ApplicationLimits.LabelLength} caracteres.");
        RuleFor(r => r.CvLabel).MaximumLength(ApplicationLimits.LabelLength).WithMessage($"La etiqueta de CV admite hasta {ApplicationLimits.LabelLength} caracteres.");
        RuleFor(r => r.Description).MaximumLength(ApplicationLimits.DescriptionLength).WithMessage($"La descripción admite hasta {ApplicationLimits.DescriptionLength} caracteres.");
        RuleFor(r => r.ApplyUrl).Must(u => u is null || (u.IsAbsoluteUri && (u.Scheme == Uri.UriSchemeHttps || u.Scheme == Uri.UriSchemeHttp)))
            .WithMessage("La URL debe ser absoluta (http o https).")
            .Must(u => u is null || u.OriginalString.Length <= ApplicationLimits.UrlLength)
            .WithMessage($"La URL admite hasta {ApplicationLimits.UrlLength} caracteres.");
    }
}

/// <summary>Título y empresa confirmados, si llegan, con los mismos límites.</summary>
internal sealed class MarkAppliedValidator : AbstractValidator<MarkAppliedRequest>
{
    public MarkAppliedValidator()
    {
        RuleFor(r => r.SourceId).NotEmpty().WithMessage("Indica la fuente.");
        RuleFor(r => r.ExternalId).NotEmpty().WithMessage("Indica la oferta.");
        RuleFor(r => r.Title).MaximumLength(ApplicationLimits.TitleLength).WithMessage($"El título admite hasta {ApplicationLimits.TitleLength} caracteres.");
        RuleFor(r => r.Company).MaximumLength(ApplicationLimits.TitleLength).WithMessage($"La empresa admite hasta {ApplicationLimits.TitleLength} caracteres.");
    }
}
