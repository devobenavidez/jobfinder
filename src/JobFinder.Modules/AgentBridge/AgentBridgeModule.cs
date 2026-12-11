using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace JobFinder.Modules.AgentBridge;

/// <summary>Registro y rutas del módulo de puente al agente (JF-007).</summary>
public static class AgentBridgeModule
{
    public static IServiceCollection AddAgentBridgeModule(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddOptions<AgentOptions>().BindConfiguration(AgentOptions.SectionName);

        // Resolver una única instancia de AgentPaths: lee IHostEnvironment para la ruta base
        // (así tests y producción comparten shape).
        services.AddSingleton(sp => AgentPathsFactory.Resolve(
            sp.GetRequiredService<IOptions<AgentOptions>>(),
            sp.GetRequiredService<IHostEnvironment>()));

        // PromptBuilder lee la plantilla al construir: un singleton evita I/O por request.
        services.AddSingleton(sp => new PromptBuilder(sp.GetRequiredService<AgentPaths>()));

        // ResultValidator lee y parsea el esquema una vez (JsonSchema.Net registra en global).
        services.AddSingleton(sp => new ResultValidator(sp.GetRequiredService<AgentPaths>().SchemaPath));

        services.AddSingleton<IAgentBridge>(sp => new FileAgentBridge(
            sp.GetRequiredService<PromptBuilder>(),
            sp.GetRequiredService<AgentPaths>()));

        services.AddSingleton<AgentResultProcessor>();
        services.AddHostedService<AgentResultWatcher>();

        return services;
    }

    public static IEndpointRouteBuilder MapAgentBridgeEndpoints(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        RouteGroupBuilder analyses = endpoints.MapGroup("/api/analyses").WithTags("Analyses");

        analyses.MapPost("/", AgentEndpoints.CreateAsync)
            .WithName("CreateAnalysis")
            .WithSummary("Pide un análisis del grupo con el perfil vigente (AGT-005)")
            .ProducesProblem(StatusCodes.Status404NotFound);
        analyses.MapGet("/", AgentEndpoints.ListAsync)
            .WithName("ListAnalyses")
            .WithSummary("Histórico de análisis para un grupo");
        analyses.MapGet("/{id:guid}", AgentEndpoints.GetAsync)
            .WithName("GetAnalysis")
            .WithSummary("Detalle de un análisis (prompt si está pendiente, resultado si listo)")
            .ProducesProblem(StatusCodes.Status404NotFound);
        analyses.MapDelete("/{id:guid}", AgentEndpoints.DeleteAsync)
            .WithName("CancelAnalysis")
            .WithSummary("Cancela un pendiente o borra uno terminado (AGT-009)")
            .ProducesProblem(StatusCodes.Status404NotFound);
        analyses.MapPost("/{id:guid}/paste", AgentEndpoints.PasteAsync)
            .WithName("PasteAnalysisResult")
            .WithSummary("Pega el JSON del resultado manualmente (AGT-011)")
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        analyses.MapPost("/{id:guid}/reanalyze", AgentEndpoints.ReanalyzeAsync)
            .WithName("ReanalyzeAnalysis")
            .WithSummary("Borra la fila y arranca un nuevo pendiente (AGT-005)")
            .ProducesProblem(StatusCodes.Status404NotFound);

        return endpoints;
    }
}
