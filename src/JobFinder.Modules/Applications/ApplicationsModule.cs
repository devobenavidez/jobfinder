using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace JobFinder.Modules.Applications;

/// <summary>Rutas de postulaciones (JF-006).</summary>
public static class ApplicationsModule
{
    public static IEndpointRouteBuilder MapApplicationsEndpoints(this IEndpointRouteBuilder endpoints)
    {
        RouteGroupBuilder applications = endpoints.MapGroup("/api/applications").WithTags("Applications");
        applications.MapPost("/from-posting", ApplicationEndpoints.MarkAppliedAsync).WithName("MarkApplied").WithSummary("Marca como postulada una oferta de un resultado (APP-001)")
            .ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict);
        applications.MapPost("/", ApplicationEndpoints.CreateManualAsync).WithName("CreateManualApplication").WithSummary("Registra una postulación a mano (APP-002)")
            .ProducesProblem(StatusCodes.Status404NotFound);
        applications.MapGet("/", ApplicationEndpoints.ListAsync).WithName("ListApplications").WithSummary("Postulaciones por último cambio, con filtros");
        applications.MapGet("/{id:guid}", ApplicationEndpoints.GetAsync).WithName("GetApplication").WithSummary("Detalle con historial y contenido de la oferta")
            .ProducesProblem(StatusCodes.Status404NotFound);
        applications.MapPost("/{id:guid}/status", ApplicationEndpoints.ChangeStatusAsync).WithName("ChangeApplicationStatus").WithSummary("Cambia el estado (APP-004)")
            .ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict);
        applications.MapPost("/{id:guid}/notes", ApplicationEndpoints.AddNoteAsync).WithName("AddApplicationNote").WithSummary("Agrega una nota (APP-003)")
            .ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict);
        applications.MapPost("/{id:guid}/reopen", ApplicationEndpoints.ReopenAsync).WithName("ReopenApplication").WithSummary("Reabre un estado final (APP-004)")
            .ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict);
        applications.MapPatch("/{id:guid}", ApplicationEndpoints.UpdateAsync).WithName("UpdateApplication").WithSummary("Corrige título, empresa o etiqueta de CV")
            .ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict);
        applications.MapPost("/{id:guid}/archive", ApplicationEndpoints.ArchiveAsync).WithName("ArchiveApplication").WithSummary("Archiva (APP-005)")
            .ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict);
        applications.MapPost("/{id:guid}/unarchive", ApplicationEndpoints.UnarchiveAsync).WithName("UnarchiveApplication").WithSummary("Desarchiva (APP-005)")
            .ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict);
        applications.MapDelete("/{id:guid}", ApplicationEndpoints.DeleteAsync).WithName("DeleteApplication").WithSummary("Elimina para siempre (APP-006)")
            .ProducesProblem(StatusCodes.Status404NotFound);
        return endpoints;
    }
}
