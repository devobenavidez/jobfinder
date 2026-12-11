using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace JobFinder.Modules.AgentBridge;

/// <summary>ProblemDetails del puente al agente con <c>type</c> estable para la web.</summary>
internal static class AgentProblems
{
    public const string InvalidType = "urn:selrole:problem:agent-analysis-invalid";
    public const string NotFoundType = "urn:selrole:problem:agent-analysis-not-found";
    public const string ProfileNotFoundType = "urn:selrole:problem:agent-profile-not-found";
    public const string GroupEmptyType = "urn:selrole:problem:agent-group-empty";
    public const string RejectedType = "urn:selrole:problem:agent-result-rejected";
    public const string StateConflictType = "urn:selrole:problem:agent-state-conflict";

    public static ValidationProblem Validation(Dictionary<string, string[]> errors) =>
        TypedResults.ValidationProblem(errors, title: "El pedido de análisis no es válido.", type: InvalidType);

    public static ProblemHttpResult NotFound(Guid id) => TypedResults.Problem(
        statusCode: StatusCodes.Status404NotFound,
        title: "El análisis no existe.",
        detail: $"No hay un análisis con id {id}.",
        type: NotFoundType);

    public static ProblemHttpResult ProfileNotFound(Guid profileId) => TypedResults.Problem(
        statusCode: StatusCodes.Status404NotFound,
        title: "El perfil no existe o está archivado.",
        detail: $"No hay un perfil activo con id {profileId}.",
        type: ProfileNotFoundType);

    public static ProblemHttpResult GroupEmpty(Guid groupId) => TypedResults.Problem(
        statusCode: StatusCodes.Status404NotFound,
        title: "La oferta ya no está disponible.",
        detail: $"El grupo {groupId} no tiene ofertas abiertas en las fuentes guardadas.",
        type: GroupEmptyType);

    public static ProblemHttpResult Rejected(string reason) => TypedResults.Problem(
        statusCode: StatusCodes.Status422UnprocessableEntity,
        title: "El resultado del agente no pasó el esquema.",
        detail: reason,
        type: RejectedType);

    public static ProblemHttpResult StateConflict(string detail) => TypedResults.Problem(
        statusCode: StatusCodes.Status409Conflict,
        title: "No se puede aplicar esa acción en el estado actual.",
        detail: detail,
        type: StateConflictType);

    public static bool IsCombinationConflict(DbUpdateException exception) =>
        exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "ux_agent_analyses_combination" };
}
