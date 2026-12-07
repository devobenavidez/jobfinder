using JobFinder.Modules.Profiles.Definition;
using JobFinder.Modules.Sources;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace JobFinder.Modules.Profiles;

/// <summary>Registro y rutas del módulo de perfiles (JF-004).</summary>
public static class ProfilesModule
{
    public static IServiceCollection AddProfilesModule(this IServiceCollection services)
    {
        services.AddScoped<ProfileDefinitionValidator>();
        return services;
    }

    public static IEndpointRouteBuilder MapProfilesEndpoints(this IEndpointRouteBuilder endpoints)
    {
        RouteGroupBuilder profiles = endpoints.MapGroup("/api/profiles").WithTags("Profiles");
        profiles.MapGet("/", ProfileEndpoints.ListAsync).WithName("ListProfiles").WithSummary("Perfiles activos (o todos con includeArchived)");
        profiles.MapPost("/", ProfileEndpoints.CreateAsync).WithName("CreateProfile").WithSummary("Crea un perfil en versión 1");
        profiles.MapGet("/{id:guid}", ProfileEndpoints.GetAsync).WithName("GetProfile").WithSummary("Perfil con su definición vigente");
        profiles.MapPut("/{id:guid}", ProfileEndpoints.UpdateAsync).WithName("UpdateProfile").WithSummary("Edita; crea versión solo si cambió");
        profiles.MapGet("/{id:guid}/versions", ProfileEndpoints.ListVersionsAsync).WithName("ListProfileVersions").WithSummary("Versiones con fecha y campos cambiados");
        profiles.MapPost("/{id:guid}/archive", ProfileEndpoints.ArchiveAsync).WithName("ArchiveProfile").WithSummary("Archiva el perfil");
        profiles.MapPost("/{id:guid}/unarchive", ProfileEndpoints.UnarchiveAsync).WithName("UnarchiveProfile").WithSummary("Desarchiva el perfil");
        profiles.MapGet("/schema", () => TypedResults.Ok(ProfileSchema.Generate()))
            .WithName("GetProfileSchema")
            .WithSummary("JSON Schema vigente de la definición del perfil (ADR-008)")
            .ExcludeFromDescription(); // es un documento JSON Schema, no un modelo: el cliente generado no lo necesita

        endpoints.MapGet("/api/sources", SourcesEndpoints.List).WithTags("Sources").WithName("ListSources").WithSummary("Fuentes de empleo disponibles");
        return endpoints;
    }
}
