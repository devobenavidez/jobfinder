using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace JobFinder.Modules.Jobs;

/// <summary>Errores de búsqueda como ProblemDetails con <c>type</c> estable.</summary>
internal static class JobsProblems
{
    public const string ProfileArchivedType = "urn:selrole:problem:profile-archived";
    public const string RunNotFoundType = "urn:selrole:problem:run-not-found";
    public const string GroupAppliedType = "urn:selrole:problem:group-applied";
    public const string GroupNotFoundType = "urn:selrole:problem:group-not-found";
    public const string NotFoundType = "urn:selrole:problem:not-found";
    public const string InvalidType = "urn:selrole:problem:invalid-list-entry";

    public static ProblemHttpResult ProfileArchived(Guid id) => TypedResults.Problem(
        title: "El perfil está archivado",
        detail: $"El perfil {id} está archivado: desarchívalo para buscar con él.",
        statusCode: StatusCodes.Status409Conflict,
        type: ProfileArchivedType);

    public static ProblemHttpResult GroupApplied(Guid groupId) => TypedResults.Problem(
        title: "La oferta tiene una postulación",
        detail: $"No se puede ocultar la oferta {groupId}: ya te postulaste. La postulación sigue en Postulaciones.",
        statusCode: StatusCodes.Status409Conflict,
        type: GroupAppliedType);

    public static ProblemHttpResult GroupNotFound(Guid groupId) => TypedResults.Problem(
        title: "Oferta no encontrada",
        detail: $"No existe la oferta {groupId}.",
        statusCode: StatusCodes.Status404NotFound,
        type: GroupNotFoundType);

    public static ProblemHttpResult NotFound(string what) => TypedResults.Problem(
        title: "No encontrado",
        detail: what,
        statusCode: StatusCodes.Status404NotFound,
        type: NotFoundType);

    public static ValidationProblem Invalid(Dictionary<string, string[]> errors) =>
        TypedResults.ValidationProblem(errors, title: "Los datos no son válidos.", type: InvalidType);

    public static ProblemHttpResult RunNotFound(Guid id) => TypedResults.Problem(
        title: "Ejecución no encontrada",
        detail: $"No existe la ejecución {id}.",
        statusCode: StatusCodes.Status404NotFound,
        type: RunNotFoundType);
}
