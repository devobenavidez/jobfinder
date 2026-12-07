using JobFinder.Modules.Profiles.Definition;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace JobFinder.Modules.Profiles;

/// <summary>Errores del módulo como ProblemDetails con <c>type</c> estable.</summary>
internal static class ProfileProblems
{
    public const string Invalid = "urn:selrole:problem:profile-invalid";
    public const string NotFoundType = "urn:selrole:problem:profile-not-found";
    public const string NameTakenType = "urn:selrole:problem:profile-name-taken";

    public static ValidationProblem Validation(Dictionary<string, string[]> errors) =>
        TypedResults.ValidationProblem(errors, title: "La definición del perfil no es válida.", type: Invalid);

    public static ProblemHttpResult NotFound(Guid id) =>
        TypedResults.Problem(statusCode: StatusCodes.Status404NotFound, title: "El perfil no existe.", detail: $"No hay un perfil con id {id}.", type: NotFoundType);

    public static ProblemHttpResult NameTaken(string name) =>
        TypedResults.Problem(
            statusCode: StatusCodes.Status409Conflict,
            title: "Ya hay un perfil activo con ese nombre.",
            detail: $"Ya hay un perfil activo llamado \"{name}\". Elige otro nombre o archiva el otro perfil.",
            type: NameTakenType);

    /// <summary>Choque con el índice único de nombres activos (carrera entre dos guardados).</summary>
    public static bool IsNameConflict(DbUpdateException exception) =>
        exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "ux_search_profiles_active_name" };

    /// <summary>Normaliza y valida; devuelve los errores por campo o <c>null</c> si es válida.</summary>
    public static Dictionary<string, string[]>? Check(ProfileDefinitionValidator validator, ProfileDefinition normalized)
    {
        FluentValidation.Results.ValidationResult result = validator.Validate(normalized);
        return result.IsValid ? null : ProfileValidation.Errors(result);
    }
}
