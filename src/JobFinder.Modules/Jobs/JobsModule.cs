using JobFinder.Modules.Profiles;
using JobFinder.Modules.Profiles.Definition;
using JobFinder.Persistence;
using JobFinder.Persistence.Profiles;
using JobFinder.Sources.Abstractions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace JobFinder.Modules.Jobs;

/// <summary>Registro y rutas de búsquedas (JF-005).</summary>
public static class JobsModule
{
    public static IServiceCollection AddJobsModule(this IServiceCollection services)
    {
        services.AddSingleton<SearchRunGate>();
        services.AddScoped<SearchRunner>();
        services.AddScoped<PostingRetirement>();
        services.AddScoped<PostingStatusCheck>();
        services.AddHostedService<PostingRetirementService>();
        services.AddHostedService<PostingStatusCheckService>();
        return services;
    }

    public static IEndpointRouteBuilder MapJobsEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/profiles/{id:guid}/runs", RunAsync)
            .WithTags("Searches").WithName("RunSearch").WithSummary("Busca con la versión vigente del perfil (JOB-001)");
        endpoints.MapGet("/api/profiles/{id:guid}/runs", ListAsync)
            .WithTags("Searches").WithName("ListSearchRuns").WithSummary("Ejecuciones del perfil, la más reciente primero");
        endpoints.MapGet("/api/runs/{runId:guid}", GetAsync)
            .WithTags("Searches").WithName("GetSearchRun").WithSummary("Resultados de una ejecución");
        endpoints.MapJobsLists();
        return endpoints;
    }

    private static async Task<Results<Created<RunDetail>, ProblemHttpResult>> RunAsync(
        Guid id, JobFinderDbContext db, SearchRunner runner, IEnumerable<IJobSource> sources, TimeProvider clock, CancellationToken cancellationToken)
    {
        SearchProfile? profile = await db.SearchProfiles.AsNoTracking().SingleOrDefaultAsync(p => p.Id == id, cancellationToken).ConfigureAwait(false);
        if (profile is null)
        {
            return ProfileProblems.NotFound(id);
        }

        if (profile.ArchivedAt is not null)
        {
            return JobsProblems.ProfileArchived(id);
        }

        string json = await db.SearchProfileVersions.AsNoTracking()
            .Where(v => v.ProfileId == id && v.Number == profile.CurrentVersion)
            .Select(v => v.Definition)
            .SingleAsync(cancellationToken)
            .ConfigureAwait(false);
        Guid runId = await runner.RunAsync(id, profile.CurrentVersion, ProfileDefinitions.FromJson(json), cancellationToken).ConfigureAwait(false);
        RunDetail detail = (await RunReads.DetailAsync(db, sources, clock, runId, cancellationToken).ConfigureAwait(false))!;
        return TypedResults.Created($"/api/runs/{runId}", detail);
    }

    private static async Task<Results<Ok<List<RunSummary>>, ProblemHttpResult>> ListAsync(
        Guid id, JobFinderDbContext db, IEnumerable<IJobSource> sources, TimeProvider clock, CancellationToken cancellationToken)
    {
        if (!await db.SearchProfiles.AnyAsync(p => p.Id == id, cancellationToken).ConfigureAwait(false))
        {
            return ProfileProblems.NotFound(id);
        }

        return TypedResults.Ok(await RunReads.ListAsync(db, sources, clock, id, cancellationToken).ConfigureAwait(false));
    }

    private static async Task<Results<Ok<RunDetail>, ProblemHttpResult>> GetAsync(
        Guid runId, JobFinderDbContext db, IEnumerable<IJobSource> sources, TimeProvider clock, CancellationToken cancellationToken) =>
        await RunReads.DetailAsync(db, sources, clock, runId, cancellationToken).ConfigureAwait(false) is { } detail
            ? TypedResults.Ok(detail)
            : JobsProblems.RunNotFound(runId);
}
