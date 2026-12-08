using System.Text.Json;
using JobFinder.Modules.Jobs;
using JobFinder.Modules.Profiles;
using JobFinder.Modules.Profiles.Definition;
using JobFinder.Persistence;
using JobFinder.Persistence.Applications;
using JobFinder.Persistence.Jobs;
using JobFinder.Sources.Abstractions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace JobFinder.Modules.Applications;

/// <summary>Casos de uso de postulaciones (JF-006). Un método por caso; el mapeo está en <see cref="ApplicationsModule"/>.</summary>
internal static class ApplicationEndpoints
{
    /// <summary>"Marcar como postulada" desde el enlace de una fuente en un resultado (APP-001, APP-007).</summary>
    public static async Task<Results<Created<ApplicationDetail>, ValidationProblem, ProblemHttpResult>> MarkAppliedAsync(
        MarkAppliedRequest request, JobFinderDbContext db, IEnumerable<IJobSource> sources, TimeProvider clock, CancellationToken cancellationToken)
    {
        FluentValidation.Results.ValidationResult validation = new MarkAppliedValidator().Validate(request);
        if (!validation.IsValid)
        {
            return ApplicationProblems.Validation(ProfileValidation.Errors(validation));
        }

        if (await ExistingAsync(db, request.GroupId, cancellationToken).ConfigureAwait(false) is { } existing)
        {
            return ApplicationProblems.AlreadyApplied(existing);
        }

        var found = await db.SearchRunResults.AsNoTracking()
            .Where(r => r.RunId == request.RunId && r.GroupId == request.GroupId)
            .Join(db.SearchRuns.AsNoTracking(), r => r.RunId, run => run.Id, (r, run) => new { r.PostingIds, run.ProfileId, run.ProfileVersion })
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        if (found is null)
        {
            return ApplicationProblems.PostingNotAvailable();
        }

        StoredPosting? stored = await db.JobPostings.AsNoTracking()
            .SingleOrDefaultAsync(p => found.PostingIds.Contains(p.Id) && p.SourceId == request.SourceId && p.ExternalId == request.ExternalId, cancellationToken)
            .ConfigureAwait(false);
        SourceDescriptor[] descriptors = [.. sources.Select(s => s.Descriptor)];
        DateTimeOffset now = clock.GetUtcNow();
        TimeSpan? maxAge = SourceTerms.MaxAgeOf(descriptors, request.SourceId);
        if (stored is null || (maxAge is not null && now - stored.LastConfirmedAt >= maxAge))
        {
            return ApplicationProblems.PostingNotAvailable();
        }

        JobPosting posting = JsonSerializer.Deserialize<JobPosting>(stored.Data, ProfileJson.Options)!;
        string? title = Clean(request.Title);
        string? company = Clean(request.Company);
        if (maxAge is not null && (title is null || company is null))
        {
            // APP-007: de una fuente con antigüedad máxima solo se guarda lo que el usuario confirmó.
            Dictionary<string, string[]> errors = [];
            if (title is null)
            {
                errors["title"] = ["Confirma el título del cargo."];
            }

            if (company is null)
            {
                errors["company"] = ["Confirma la empresa."];
            }

            return ApplicationProblems.Validation(errors);
        }

        string definition = await db.SearchProfileVersions.AsNoTracking()
            .Where(v => v.ProfileId == found.ProfileId && v.Number == found.ProfileVersion)
            .Select(v => v.Definition)
            .SingleAsync(cancellationToken)
            .ConfigureAwait(false);

        var application = new Application
        {
            Id = Guid.CreateVersion7(now),
            Origin = ApplicationOrigin.Search,
            GroupId = request.GroupId,
            SourceId = stored.SourceId,
            SourceName = descriptors.FirstOrDefault(d => d.Id == stored.SourceId)?.DisplayName ?? stored.SourceId,
            ApplyUrl = posting.ApplyUrl.ToString(),
            // Lo que viene de la fuente se recorta al largo de la columna: un título enorme no es un error del usuario.
            Title = title ?? Truncate(posting.Title),
            Company = company ?? Truncate(posting.Company),
            ProfileId = found.ProfileId,
            ProfileVersion = found.ProfileVersion,
            CvLabel = ProfileDefinitions.FromJson(definition).CvLabel,
            AppliedAt = now,
            Status = ApplicationStatus.Applied,
            LastActivityAt = now,
            Snapshot = maxAge is null ? ApplicationReads.Serialize(ApplicationReads.Content(posting)) : null,
            CreatedAt = now,
        };
        application.Events.Add(Event(application, now, ApplicationEventKind.Created, null, ApplicationStatus.Applied, null));
        db.Applications.Add(application);
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException ex) when (ApplicationProblems.IsGroupConflict(ex))
        {
            db.ChangeTracker.Clear();
            return ApplicationProblems.AlreadyApplied((await ExistingAsync(db, request.GroupId, cancellationToken).ConfigureAwait(false))!.Value);
        }

        return TypedResults.Created($"/api/applications/{application.Id}", (await ApplicationReads.DetailAsync(db, sources, clock, application.Id, cancellationToken).ConfigureAwait(false))!);
    }

    /// <summary>Registra a mano una postulación hecha fuera de la app (APP-002).</summary>
    public static async Task<Results<Created<ApplicationDetail>, ValidationProblem, ProblemHttpResult>> CreateManualAsync(
        ManualApplicationRequest request, JobFinderDbContext db, IEnumerable<IJobSource> sources, TimeProvider clock, CancellationToken cancellationToken)
    {
        FluentValidation.Results.ValidationResult validation = new ManualApplicationValidator(clock).Validate(request);
        if (!validation.IsValid)
        {
            return ApplicationProblems.Validation(ProfileValidation.Errors(validation));
        }

        int? version = null;
        if (request.ProfileId is { } profileId)
        {
            version = await db.SearchProfiles.AsNoTracking().Where(p => p.Id == profileId).Select(p => (int?)p.CurrentVersion).SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
            if (version is null)
            {
                return ProfileProblems.NotFound(profileId);
            }
        }

        DateTimeOffset now = clock.GetUtcNow();
        // La API corre en la máquina del usuario: el día elegido empieza a su medianoche local, no a la de UTC
        // (con UTC, en Bogotá el 1 de noviembre se mostraba como 31 de octubre). Postgres guarda timestamptz en UTC.
        DateTime localMidnight = request.AppliedOn!.Value.ToDateTime(TimeOnly.MinValue);
        DateTimeOffset appliedAt = new DateTimeOffset(localMidnight, clock.LocalTimeZone.GetUtcOffset(localMidnight)).ToUniversalTime();
        string? description = Clean(request.Description);
        var application = new Application
        {
            Id = Guid.CreateVersion7(now),
            Origin = ApplicationOrigin.Manual,
            SourceName = Clean(request.SourceName),
            ApplyUrl = request.ApplyUrl?.ToString(),
            Title = request.Title!.Trim(),
            Company = request.Company!.Trim(),
            ProfileId = request.ProfileId,
            ProfileVersion = version,
            CvLabel = Clean(request.CvLabel),
            AppliedAt = appliedAt,
            Status = ApplicationStatus.Applied,
            // APP-003: el reloj corre desde que se postuló, aunque se registre después.
            LastActivityAt = appliedAt < now ? appliedAt : now,
            // La descripción pegada por el usuario es su dato (APP-002).
            Snapshot = description is null ? null : ApplicationReads.Serialize(new ApplicationContent(null, null, description, null, [], [], null, null, null, null)),
            CreatedAt = now,
        };
        application.Events.Add(Event(application, now, ApplicationEventKind.Created, null, ApplicationStatus.Applied, null));
        db.Applications.Add(application);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return TypedResults.Created($"/api/applications/{application.Id}", (await ApplicationReads.DetailAsync(db, sources, clock, application.Id, cancellationToken).ConfigureAwait(false))!);
    }

    /// <summary>Lista por último cambio; sin <paramref name="archived"/>, solo las activas (APP-005).</summary>
    public static async Task<Ok<List<ApplicationSummary>>> ListAsync(
        JobFinderDbContext db, TimeProvider clock, CancellationToken cancellationToken,
        ApplicationStatus? status = null, Guid? profileId = null, bool? stale = null, bool archived = false)
    {
        List<Application> applications = await db.Applications.AsNoTracking()
            .Where(a => archived ? a.ArchivedAt != null : a.ArchivedAt == null)
            .Where(a => status == null || a.Status == status)
            .Where(a => profileId == null || a.ProfileId == profileId)
            .OrderByDescending(a => a.LastActivityAt).ThenByDescending(a => a.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        DateTimeOffset now = clock.GetUtcNow();
        Dictionary<Guid, int> days = await ApplicationReads.StaleAfterDaysAsync(db, applications.Select(a => a.ProfileId), cancellationToken).ConfigureAwait(false);
        Dictionary<Guid, ClosedNotice> closed = await ApplicationReads.ClosedAsync(db, applications, now, cancellationToken).ConfigureAwait(false);
        return TypedResults.Ok(applications
            .Select(a => ApplicationReads.Summary(a, now, ApplicationReads.StaleAfterDays(days, a.ProfileId), closed.GetValueOrDefault(a.Id)))
            .Where(s => stale is null || s.Stale == stale)
            .ToList());
    }

    public static async Task<Results<Ok<ApplicationDetail>, ProblemHttpResult>> GetAsync(
        Guid id, JobFinderDbContext db, IEnumerable<IJobSource> sources, TimeProvider clock, CancellationToken cancellationToken) =>
        await ApplicationReads.DetailAsync(db, sources, clock, id, cancellationToken).ConfigureAwait(false) is { } detail
            ? TypedResults.Ok(detail)
            : ApplicationProblems.NotFound(id);

    /// <summary>Cambia a un estado posterior o final, con nota opcional (APP-004); reinicia el reloj (APP-003).</summary>
    public static async Task<Results<Ok<ApplicationDetail>, ValidationProblem, ProblemHttpResult>> ChangeStatusAsync(
        Guid id, ChangeStatusRequest request, JobFinderDbContext db, IEnumerable<IJobSource> sources, TimeProvider clock, CancellationToken cancellationToken)
    {
        if (request.Status is not { } status)
        {
            return ApplicationProblems.Validation(new() { ["status"] = ["Elige el nuevo estado."] });
        }

        if (NoteError(request.Note, required: false) is { } error)
        {
            return error;
        }

        Application? application = await db.Applications.SingleOrDefaultAsync(a => a.Id == id, cancellationToken).ConfigureAwait(false);
        if (application is null)
        {
            return ApplicationProblems.NotFound(id);
        }

        if (!ApplicationStates.CanMove(application.Status, status))
        {
            return ApplicationProblems.Transition(ApplicationStates.IsFinal(application.Status)
                ? "La postulación está en un estado final: usa \"Reabrir\" para cambiarla."
                : $"Desde {application.Status} solo se pasa a un estado posterior o final.");
        }

        DateTimeOffset now = clock.GetUtcNow();
        db.ApplicationEvents.Add(Event(application, now, ApplicationEventKind.Status, application.Status, status, Clean(request.Note)));
        application.Status = status;
        application.LastActivityAt = now;
        if (!await SaveAsync(db, cancellationToken).ConfigureAwait(false))
        {
            return ApplicationProblems.Changed(id);
        }

        return TypedResults.Ok((await ApplicationReads.DetailAsync(db, sources, clock, id, cancellationToken).ConfigureAwait(false))!);
    }

    /// <summary>Agrega una nota con fecha; reinicia el reloj de "Sin respuesta" (APP-003).</summary>
    public static async Task<Results<Ok<ApplicationDetail>, ValidationProblem, ProblemHttpResult>> AddNoteAsync(
        Guid id, AddNoteRequest request, JobFinderDbContext db, IEnumerable<IJobSource> sources, TimeProvider clock, CancellationToken cancellationToken)
    {
        if (NoteError(request.Note, required: true) is { } error)
        {
            return error;
        }

        Application? application = await db.Applications.SingleOrDefaultAsync(a => a.Id == id, cancellationToken).ConfigureAwait(false);
        if (application is null)
        {
            return ApplicationProblems.NotFound(id);
        }

        DateTimeOffset now = clock.GetUtcNow();
        db.ApplicationEvents.Add(Event(application, now, ApplicationEventKind.Note, null, null, Clean(request.Note)));
        application.LastActivityAt = now;
        if (!await SaveAsync(db, cancellationToken).ConfigureAwait(false))
        {
            return ApplicationProblems.Changed(id);
        }

        return TypedResults.Ok((await ApplicationReads.DetailAsync(db, sources, clock, id, cancellationToken).ConfigureAwait(false))!);
    }

    /// <summary>"Reabrir": un estado final vuelve al anterior (APP-004).</summary>
    public static async Task<Results<Ok<ApplicationDetail>, ProblemHttpResult>> ReopenAsync(
        Guid id, JobFinderDbContext db, IEnumerable<IJobSource> sources, TimeProvider clock, CancellationToken cancellationToken)
    {
        Application? application = await db.Applications.Include(a => a.Events).SingleOrDefaultAsync(a => a.Id == id, cancellationToken).ConfigureAwait(false);
        if (application is null)
        {
            return ApplicationProblems.NotFound(id);
        }

        if (ApplicationStates.ReopenTarget(application.Status, application.Events) is not { } target)
        {
            return ApplicationProblems.Transition("Solo se reabre una postulación en estado final.");
        }

        DateTimeOffset now = clock.GetUtcNow();
        db.ApplicationEvents.Add(Event(application, now, ApplicationEventKind.Reopen, application.Status, target, null));
        application.Status = target;
        application.LastActivityAt = now;
        if (!await SaveAsync(db, cancellationToken).ConfigureAwait(false))
        {
            return ApplicationProblems.Changed(id);
        }

        return TypedResults.Ok((await ApplicationReads.DetailAsync(db, sources, clock, id, cancellationToken).ConfigureAwait(false))!);
    }

    /// <summary>Corrige título, empresa o etiqueta de CV; no reinicia el reloj (APP-003).</summary>
    public static async Task<Results<Ok<ApplicationDetail>, ValidationProblem, ProblemHttpResult>> UpdateAsync(
        Guid id, UpdateApplicationRequest request, JobFinderDbContext db, IEnumerable<IJobSource> sources, TimeProvider clock, CancellationToken cancellationToken)
    {
        Dictionary<string, string[]> errors = [];
        if (request.Title is not null && (Clean(request.Title) is null || request.Title.Length > ApplicationLimits.TitleLength))
        {
            errors["title"] = ["El título no puede quedar vacío ni pasar de 300 caracteres."];
        }

        if (request.Company is not null && (Clean(request.Company) is null || request.Company.Length > ApplicationLimits.TitleLength))
        {
            errors["company"] = ["La empresa no puede quedar vacía ni pasar de 300 caracteres."];
        }

        if (request.CvLabel is { Length: > ApplicationLimits.LabelLength })
        {
            errors["cvLabel"] = ["La etiqueta de CV admite hasta 200 caracteres."];
        }

        if (errors.Count > 0)
        {
            return ApplicationProblems.Validation(errors);
        }

        Application? application = await db.Applications.SingleOrDefaultAsync(a => a.Id == id, cancellationToken).ConfigureAwait(false);
        if (application is null)
        {
            return ApplicationProblems.NotFound(id);
        }

        application.Title = Clean(request.Title) ?? application.Title;
        application.Company = Clean(request.Company) ?? application.Company;
        if (request.CvLabel is not null)
        {
            application.CvLabel = Clean(request.CvLabel);
        }

        if (!await SaveAsync(db, cancellationToken).ConfigureAwait(false))
        {
            return ApplicationProblems.Changed(id);
        }

        return TypedResults.Ok((await ApplicationReads.DetailAsync(db, sources, clock, id, cancellationToken).ConfigureAwait(false))!);
    }

    /// <summary>Archiva sin perder nada (APP-005); no reinicia el reloj. Idempotente.</summary>
    public static async Task<Results<Ok<ApplicationDetail>, ProblemHttpResult>> ArchiveAsync(
        Guid id, JobFinderDbContext db, IEnumerable<IJobSource> sources, TimeProvider clock, CancellationToken cancellationToken) =>
        await SetArchivedAsync(id, archived: true, db, sources, clock, cancellationToken).ConfigureAwait(false);

    /// <summary>Desarchiva (APP-005). Idempotente.</summary>
    public static async Task<Results<Ok<ApplicationDetail>, ProblemHttpResult>> UnarchiveAsync(
        Guid id, JobFinderDbContext db, IEnumerable<IJobSource> sources, TimeProvider clock, CancellationToken cancellationToken) =>
        await SetArchivedAsync(id, archived: false, db, sources, clock, cancellationToken).ConfigureAwait(false);

    /// <summary>Elimina para siempre, con su historial (APP-006). Solo por acción explícita del usuario.</summary>
    public static async Task<Results<NoContent, ProblemHttpResult>> DeleteAsync(Guid id, JobFinderDbContext db, CancellationToken cancellationToken)
    {
        Application? application = await db.Applications.SingleOrDefaultAsync(a => a.Id == id, cancellationToken).ConfigureAwait(false);
        if (application is null)
        {
            return ApplicationProblems.NotFound(id);
        }

        db.Applications.Remove(application);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return TypedResults.NoContent();
    }

    private static async Task<Results<Ok<ApplicationDetail>, ProblemHttpResult>> SetArchivedAsync(
        Guid id, bool archived, JobFinderDbContext db, IEnumerable<IJobSource> sources, TimeProvider clock, CancellationToken cancellationToken)
    {
        Application? application = await db.Applications.SingleOrDefaultAsync(a => a.Id == id, cancellationToken).ConfigureAwait(false);
        if (application is null)
        {
            return ApplicationProblems.NotFound(id);
        }

        if ((application.ArchivedAt is not null) != archived)
        {
            application.ArchivedAt = archived ? clock.GetUtcNow() : null;
            if (!await SaveAsync(db, cancellationToken).ConfigureAwait(false))
            {
                return ApplicationProblems.Changed(id);
            }
        }

        return TypedResults.Ok((await ApplicationReads.DetailAsync(db, sources, clock, id, cancellationToken).ConfigureAwait(false))!);
    }

    private static async Task<Guid?> ExistingAsync(JobFinderDbContext db, Guid groupId, CancellationToken cancellationToken) =>
        await db.Applications.AsNoTracking().Where(a => a.GroupId == groupId).Select(a => (Guid?)a.Id).SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);

    private static ApplicationEvent Event(Application application, DateTimeOffset at, ApplicationEventKind kind, ApplicationStatus? from, ApplicationStatus? to, string? note) => new()
    {
        Id = Guid.CreateVersion7(at),
        ApplicationId = application.Id,
        At = at,
        Kind = kind,
        FromStatus = from,
        ToStatus = to,
        Note = note,
    };

    private static ValidationProblem? NoteError(string? note, bool required)
    {
        if (required && Clean(note) is null)
        {
            return ApplicationProblems.Validation(new() { ["note"] = ["Escribe la nota."] });
        }

        return note is { Length: > ApplicationLimits.NoteLength }
            ? ApplicationProblems.Validation(new() { ["note"] = [$"La nota admite hasta {ApplicationLimits.NoteLength} caracteres."] })
            : null;
    }

    /// <summary>Guarda; <c>false</c> si otro cambio a la misma postulación se guardó antes (token <c>xmin</c>).</summary>
    private static async Task<bool> SaveAsync(JobFinderDbContext db, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
    }

    private static string Truncate(string text) => text.Length <= ApplicationLimits.TitleLength ? text : text[..ApplicationLimits.TitleLength];

    private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
