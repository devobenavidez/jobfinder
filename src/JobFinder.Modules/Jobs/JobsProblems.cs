using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace JobFinder.Modules.Jobs;

/// <summary>Errores de búsqueda como ProblemDetails con <c>type</c> estable.</summary>
internal static class JobsProblems
{
    public const string ProfileArchivedType = "urn:selrole:problem:profile-archived";
    public const string RunNotFoundType = "urn:selrole:problem:run-not-found";

    public static ProblemHttpResult ProfileArchived(Guid id) => TypedResults.Problem(
        title: "El perfil está archivado",
        detail: $"El perfil {id} está archivado: desarchívalo para buscar con él.",
        statusCode: StatusCodes.Status409Conflict,
        type: ProfileArchivedType);

    public static ProblemHttpResult RunNotFound(Guid id) => TypedResults.Problem(
        title: "Ejecución no encontrada",
        detail: $"No existe la ejecución {id}.",
        statusCode: StatusCodes.Status404NotFound,
        type: RunNotFoundType);
}
