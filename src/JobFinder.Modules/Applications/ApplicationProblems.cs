using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace JobFinder.Modules.Applications;

/// <summary>Errores de postulaciones como ProblemDetails con <c>type</c> estable.</summary>
internal static class ApplicationProblems
{
    public const string InvalidType = "urn:selrole:problem:application-invalid";
    public const string NotFoundType = "urn:selrole:problem:application-not-found";
    public const string AlreadyAppliedType = "urn:selrole:problem:application-exists";
    public const string PostingNotAvailableType = "urn:selrole:problem:posting-not-available";
    public const string TransitionType = "urn:selrole:problem:application-transition";
    public const string ChangedType = "urn:selrole:problem:application-changed";

    public static ValidationProblem Validation(Dictionary<string, string[]> errors) =>
        TypedResults.ValidationProblem(errors, title: "La postulación no es válida.", type: InvalidType);

    public static ProblemHttpResult NotFound(Guid id) => TypedResults.Problem(
        statusCode: StatusCodes.Status404NotFound, title: "La postulación no existe.", detail: $"No hay una postulación con id {id}.", type: NotFoundType);

    /// <summary>APP-001: el grupo ya tiene postulación; <c>applicationId</c> lleva a ella.</summary>
    public static ProblemHttpResult AlreadyApplied(Guid applicationId) => TypedResults.Problem(
        statusCode: StatusCodes.Status409Conflict,
        title: "Ya marcaste esta oferta como postulada.",
        detail: "Esta oferta ya tiene una postulación.",
        type: AlreadyAppliedType,
        extensions: new Dictionary<string, object?> { ["applicationId"] = applicationId });

    public static ProblemHttpResult PostingNotAvailable() => TypedResults.Problem(
        statusCode: StatusCodes.Status404NotFound,
        title: "La oferta ya no está disponible.",
        detail: "La oferta no está en esa ejecución o su fuente la retiró por sus términos.",
        type: PostingNotAvailableType);

    public static ProblemHttpResult Transition(string detail) => TypedResults.Problem(
        statusCode: StatusCodes.Status409Conflict, title: "Ese cambio de estado no está permitido.", detail: detail, type: TransitionType);

    /// <summary>Otro cambio a la misma postulación se guardó antes: no se aplican los dos.</summary>
    public static ProblemHttpResult Changed(Guid id) => TypedResults.Problem(
        statusCode: StatusCodes.Status409Conflict,
        title: "La postulación cambió mientras tanto.",
        detail: $"La postulación {id} se modificó en otra pestaña o acción. Recarga y vuelve a intentar.",
        type: ChangedType);

    /// <summary>Choque con el índice único de un grupo (dos marcas a la vez).</summary>
    public static bool IsGroupConflict(DbUpdateException exception) =>
        exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "ux_applications_group" };
}
