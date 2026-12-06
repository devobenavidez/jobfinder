using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace JobFinder.Modules.Health;

public static class HealthEndpoint
{
    /// <summary>Nombre con el que el host registra el chequeo de PostgreSQL.</summary>
    public const string DatabaseCheck = "database";

    public static IEndpointRouteBuilder MapHealthEndpoint(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/health", GetHealthAsync)
            .WithName("GetHealth")
            .WithTags("Health")
            .WithSummary("Estado de la API y de PostgreSQL")
            .Produces<HealthResponse>(StatusCodes.Status503ServiceUnavailable);

        return endpoints;
    }

    internal static async Task<Results<Ok<HealthResponse>, JsonHttpResult<HealthResponse>>> GetHealthAsync(
        HealthCheckService healthChecks,
        CancellationToken cancellationToken)
    {
        HealthReport report = await healthChecks.CheckHealthAsync(cancellationToken).ConfigureAwait(false);

        HealthState database = report.Entries.TryGetValue(DatabaseCheck, out HealthReportEntry entry)
            ? ToState(entry.Status)
            : HealthState.Unhealthy;

        HealthResponse body = new(ToState(report.Status), database);

        return report.Status == HealthStatus.Unhealthy
            ? TypedResults.Json(body, statusCode: StatusCodes.Status503ServiceUnavailable)
            : TypedResults.Ok(body);
    }

    private static HealthState ToState(HealthStatus status) => status switch
    {
        HealthStatus.Healthy => HealthState.Healthy,
        HealthStatus.Degraded => HealthState.Degraded,
        _ => HealthState.Unhealthy,
    };
}
