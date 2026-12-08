using System.Text.Json;
using FluentValidation;
using JobFinder.Modules.Jobs.Matching;
using JobFinder.Modules.Profiles.Definition;
using JobFinder.Persistence;
using JobFinder.Persistence.Jobs;
using JobFinder.Sources.Abstractions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace JobFinder.Modules.Jobs;

/// <summary>
/// Empresas bloqueadas (JOB-012) y ofertas ocultas (JOB-013): listas globales que la búsqueda aplica
/// desde la siguiente ejecución y que el usuario deshace (JOB-014). Nunca tocan postulaciones.
/// </summary>
internal static class JobsLists
{
    public const int CompanyLength = 300;
    public const int ReasonLength = 500;

    public static IEndpointRouteBuilder MapJobsLists(this IEndpointRouteBuilder endpoints)
    {
        RouteGroupBuilder blocked = endpoints.MapGroup("/api/blocked-companies").WithTags("Searches");
        blocked.MapGet("/", ListBlockedAsync).WithName("ListBlockedCompanies").WithSummary("Empresas bloqueadas, con sus postulaciones (JOB-012)");
        blocked.MapPost("/", BlockAsync).WithName("BlockCompany").WithSummary("Bloquea una empresa en todas las búsquedas (JOB-012)");
        blocked.MapDelete("/{id:guid}", UnblockAsync).WithName("UnblockCompany").WithSummary("Desbloquea una empresa")
            .ProducesProblem(StatusCodes.Status404NotFound);

        RouteGroupBuilder hidden = endpoints.MapGroup("/api/hidden-groups").WithTags("Searches");
        hidden.MapGet("/", ListHiddenAsync).WithName("ListHiddenGroups").WithSummary("Ofertas ocultas (JOB-013)");
        hidden.MapPost("/", HideAsync).WithName("HideGroup").WithSummary("Oculta una oferta en todas las búsquedas (JOB-013)")
            .ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict);
        hidden.MapDelete("/{groupId:guid}", UnhideAsync).WithName("UnhideGroup").WithSummary("Vuelve a mostrar una oferta")
            .ProducesProblem(StatusCodes.Status404NotFound);
        return endpoints;
    }

    private static async Task<Ok<List<BlockedCompanyItem>>> ListBlockedAsync(JobFinderDbContext db, CancellationToken cancellationToken)
    {
        List<BlockedCompany> companies = await db.BlockedCompanies.AsNoTracking().OrderBy(b => b.CompanyName).ToListAsync(cancellationToken).ConfigureAwait(false);
        Dictionary<string, int> applications = await ApplicationsByCompanyAsync(db, cancellationToken).ConfigureAwait(false);
        return TypedResults.Ok(companies.Select(b => Item(b, applications)).ToList());
    }

    /// <summary>Idempotente: una empresa ya bloqueada (mismo nombre normalizado) devuelve la existente.</summary>
    private static async Task<Results<Created<BlockedCompanyItem>, Ok<BlockedCompanyItem>, ValidationProblem>> BlockAsync(
        BlockCompanyRequest request, JobFinderDbContext db, TimeProvider clock, CancellationToken cancellationToken)
    {
        FluentValidation.Results.ValidationResult validation = new BlockCompanyValidator().Validate(request);
        if (!validation.IsValid)
        {
            return JobsProblems.Invalid(ProfileValidation.Errors(validation));
        }

        string name = request.Company!.Trim();
        string key = JobGrouping.CompanyKey(name);
        Dictionary<string, int> applications = await ApplicationsByCompanyAsync(db, cancellationToken).ConfigureAwait(false);
        if (await db.BlockedCompanies.AsNoTracking().SingleOrDefaultAsync(b => b.CompanyKey == key, cancellationToken).ConfigureAwait(false) is { } existing)
        {
            return TypedResults.Ok(Item(existing, applications));
        }

        DateTimeOffset now = clock.GetUtcNow();
        var blocked = new BlockedCompany { Id = Guid.CreateVersion7(now), CompanyKey = key, CompanyName = name, CreatedAt = now };
        db.BlockedCompanies.Add(blocked);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return TypedResults.Created($"/api/blocked-companies/{blocked.Id}", Item(blocked, applications));
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> UnblockAsync(Guid id, JobFinderDbContext db, CancellationToken cancellationToken) =>
        await db.BlockedCompanies.Where(b => b.Id == id).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false) > 0
            ? TypedResults.NoContent()
            : JobsProblems.NotFound($"No hay una empresa bloqueada con id {id}.");

    private static async Task<Ok<List<HiddenGroupItem>>> ListHiddenAsync(
        JobFinderDbContext db, IEnumerable<IJobSource> sources, TimeProvider clock, CancellationToken cancellationToken)
    {
        List<HiddenGroup> hidden = await db.HiddenGroups.AsNoTracking().OrderByDescending(h => h.CreatedAt).ToListAsync(cancellationToken).ConfigureAwait(false);
        Guid[] groups = [.. hidden.Select(h => h.GroupId)];
        List<StoredPosting> postings = await db.JobPostings.AsNoTracking().Where(p => groups.Contains(p.GroupId)).ToListAsync(cancellationToken).ConfigureAwait(false);
        Dictionary<string, SourceDescriptor> descriptors = sources.ToDictionary(s => s.Descriptor.Id, s => s.Descriptor, StringComparer.Ordinal);
        DateTimeOffset now = clock.GetUtcNow();
        return TypedResults.Ok(hidden.Select(h => HiddenItem(h, postings.Where(p => p.GroupId == h.GroupId), descriptors, now)).ToList());
    }

    private static async Task<Results<Created<HiddenGroupItem>, ValidationProblem, ProblemHttpResult>> HideAsync(
        HideGroupRequest request, JobFinderDbContext db, IEnumerable<IJobSource> sources, TimeProvider clock, CancellationToken cancellationToken)
    {
        FluentValidation.Results.ValidationResult validation = new HideGroupValidator().Validate(request);
        if (!validation.IsValid)
        {
            return JobsProblems.Invalid(ProfileValidation.Errors(validation));
        }

        Guid groupId = request.GroupId!.Value;
        bool known = await db.PostingIdentities.AnyAsync(p => p.GroupId == groupId, cancellationToken).ConfigureAwait(false)
            || await db.JobPostings.AnyAsync(p => p.GroupId == groupId, cancellationToken).ConfigureAwait(false);
        if (!known)
        {
            return JobsProblems.GroupNotFound(groupId);
        }

        // JOB-013: lo postulado no se oculta; la postulación es del usuario y sigue en Postulaciones.
        if (await db.Applications.AnyAsync(a => a.GroupId == groupId, cancellationToken).ConfigureAwait(false))
        {
            return JobsProblems.GroupApplied(groupId);
        }

        DateTimeOffset now = clock.GetUtcNow();
        HiddenGroup? hidden = await db.HiddenGroups.SingleOrDefaultAsync(h => h.GroupId == groupId, cancellationToken).ConfigureAwait(false);
        if (hidden is null)
        {
            hidden = new HiddenGroup { GroupId = groupId, CreatedAt = now };
            db.HiddenGroups.Add(hidden);
        }

        hidden.Reason = string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim();
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        List<StoredPosting> postings = await db.JobPostings.AsNoTracking().Where(p => p.GroupId == groupId).ToListAsync(cancellationToken).ConfigureAwait(false);
        HiddenGroupItem item = HiddenItem(hidden, postings, sources.ToDictionary(s => s.Descriptor.Id, s => s.Descriptor, StringComparer.Ordinal), now);
        return TypedResults.Created($"/api/hidden-groups/{groupId}", item);
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> UnhideAsync(Guid groupId, JobFinderDbContext db, CancellationToken cancellationToken) =>
        await db.HiddenGroups.Where(h => h.GroupId == groupId).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false) > 0
            ? TypedResults.NoContent()
            : JobsProblems.NotFound($"La oferta {groupId} no está oculta.");

    private static BlockedCompanyItem Item(BlockedCompany b, Dictionary<string, int> applications) =>
        new(b.Id, b.CompanyName, b.CreatedAt, applications.GetValueOrDefault(b.CompanyKey));

    /// <summary>Postulaciones por empresa normalizada (pocas: se cuentan en memoria).</summary>
    private static async Task<Dictionary<string, int>> ApplicationsByCompanyAsync(JobFinderDbContext db, CancellationToken cancellationToken)
    {
        List<string> companies = await db.Applications.AsNoTracking().Select(a => a.Company).ToListAsync(cancellationToken).ConfigureAwait(false);
        return companies.GroupBy(JobGrouping.CompanyKey, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);
    }

    /// <summary>Título y empresa vivos de la primera oferta que todavía se puede mostrar (JOB-011).</summary>
    private static HiddenGroupItem HiddenItem(
        HiddenGroup hidden, IEnumerable<StoredPosting> postings, Dictionary<string, SourceDescriptor> descriptors, DateTimeOffset now)
    {
        TimeSpan unknownMaxAge = SourceTerms.UnknownSourceMaxAge(descriptors.Values);
        List<StoredPosting> current = [.. postings
            .Where(p => (descriptors.TryGetValue(p.SourceId, out SourceDescriptor? d) ? d.Cache.MaxAge : unknownMaxAge) is not { } max
                || now - p.LastConfirmedAt < max)
            .OrderBy(p => p.SourceId, StringComparer.Ordinal)];
        JobPosting? first = current.Count > 0 ? JsonSerializer.Deserialize<JobPosting>(current[0].Data, ProfileJson.Options) : null;
        return new HiddenGroupItem(
            hidden.GroupId, hidden.Reason, hidden.CreatedAt, first?.Title, first?.Company,
            [.. current.Select(p => descriptors.TryGetValue(p.SourceId, out SourceDescriptor? d) ? d.DisplayName : p.SourceId).Distinct()]);
    }

    private sealed class BlockCompanyValidator : AbstractValidator<BlockCompanyRequest>
    {
        public BlockCompanyValidator()
        {
            RuleFor(r => r.Company).Must(c => !string.IsNullOrWhiteSpace(c)).WithMessage("Indica la empresa.")
                .Must(c => c is null || c.Trim().Length <= CompanyLength).WithMessage($"La empresa admite hasta {CompanyLength} caracteres.")
                .Must(c => string.IsNullOrWhiteSpace(c) || JobGrouping.CompanyKey(c).Length > 0).WithMessage("La empresa necesita letras o números.");
        }
    }

    private sealed class HideGroupValidator : AbstractValidator<HideGroupRequest>
    {
        public HideGroupValidator()
        {
            RuleFor(r => r.GroupId).NotNull().WithMessage("Indica la oferta.");
            RuleFor(r => r.Reason).MaximumLength(ReasonLength).WithMessage($"El motivo admite hasta {ReasonLength} caracteres.");
        }
    }
}
