using System.Text.Json;
using JobFinder.Modules.Profiles.Definition;
using JobFinder.Persistence;
using JobFinder.Persistence.AgentBridge;
using JobFinder.Persistence.Jobs;
using JobFinder.Persistence.Profiles;
using JobFinder.Sources.Abstractions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace JobFinder.Modules.AgentBridge;

/// <summary>Casos de uso del puente al agente (JF-007). Un método por caso; la ruta vive en <see cref="AgentBridgeModule"/>.</summary>
internal static class AgentEndpoints
{
    /// <summary>
    /// <c>POST /api/analyses</c>: crea un <c>Pending</c> si no existe para la combinación
    /// <c>(grupo, perfil-versión, plantilla-versión)</c>; si existe, lo devuelve sin duplicar
    /// (AGT-005).
    /// </summary>
    public static async Task<Results<Created<AgentAnalysisSummary>, Ok<AgentAnalysisSummary>, ValidationProblem, ProblemHttpResult>> CreateAsync(
        CreateAnalysisRequest request,
        JobFinderDbContext db,
        IAgentBridge bridge,
        AgentPaths paths,
        TimeProvider clock,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } errors)
        {
            return AgentProblems.Validation(errors);
        }

        ProfileCursor? profile = await db.SearchProfiles.AsNoTracking()
            .Where(p => p.Id == request.ProfileId && p.ArchivedAt == null)
            .Select(p => new ProfileCursor(p.Id, p.CurrentVersion))
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        if (profile is null)
        {
            return AgentProblems.ProfileNotFound(request.ProfileId);
        }

        string templateVersion = PromptBuilder.CurrentTemplateVersion;

        AgentAnalysis? existing = await db.AgentAnalyses.AsNoTracking()
            .SingleOrDefaultAsync(
                a => a.GroupId == request.GroupId
                    && a.ProfileId == profile.Id
                    && a.ProfileVersion == profile.CurrentVersion
                    && a.TemplateVersion == templateVersion,
                cancellationToken)
            .ConfigureAwait(false);
        if (existing is not null)
        {
            return TypedResults.Ok(AgentReads.Summary(existing));
        }

        List<JobPosting> postings = await LoadPostingsAsync(db, request.GroupId, cancellationToken).ConfigureAwait(false);
        if (postings.Count == 0)
        {
            return AgentProblems.GroupEmpty(request.GroupId);
        }

        string? definitionJson = await db.SearchProfileVersions.AsNoTracking()
            .Where(v => v.ProfileId == profile.Id && v.Number == profile.CurrentVersion)
            .Select(v => v.Definition)
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        if (definitionJson is null)
        {
            return AgentProblems.ProfileNotFound(request.ProfileId);
        }

        ProfileDefinition definition = ProfileDefinitions.FromJson(definitionJson);
        DateTimeOffset now = clock.GetUtcNow();
        Guid analysisId = Guid.CreateVersion7(now);
        AgentRequest agentRequest = new(analysisId, request.GroupId, definition, profile.CurrentVersion, postings);

        AgentRequestRef refs = await bridge.ExportAsync(agentRequest, cancellationToken).ConfigureAwait(false);

        var row = new AgentAnalysis
        {
            Id = analysisId,
            GroupId = request.GroupId,
            ProfileId = profile.Id,
            ProfileVersion = profile.CurrentVersion,
            TemplateVersion = refs.TemplateVersion,
            PromptSha256 = refs.BodySha256,
            Status = AgentAnalysisStatus.Pending,
            RequestedAt = now,
        };
        db.AgentAnalyses.Add(row);
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException ex) when (AgentProblems.IsCombinationConflict(ex))
        {
            // Carrera: otro pedido creó la combinación entre nuestras consultas. Deshacemos el
            // archivo del inbox y devolvemos la fila ya existente (idempotencia de AGT-005).
            TryDelete(refs.PromptPath);
            db.ChangeTracker.Clear();
            AgentAnalysis winner = await db.AgentAnalyses.AsNoTracking().SingleAsync(
                a => a.GroupId == request.GroupId
                    && a.ProfileId == profile.Id
                    && a.ProfileVersion == profile.CurrentVersion
                    && a.TemplateVersion == templateVersion,
                cancellationToken)
                .ConfigureAwait(false);
            return TypedResults.Ok(AgentReads.Summary(winner));
        }

        return TypedResults.Created($"/api/analyses/{row.Id}", AgentReads.Summary(row));
    }

    /// <summary><c>GET /api/analyses?groupId=&lt;id&gt;</c>: histórico por grupo (una fila por combinación).</summary>
    public static async Task<Ok<List<AgentAnalysisSummary>>> ListAsync(
        Guid groupId, JobFinderDbContext db, CancellationToken cancellationToken)
    {
        List<AgentAnalysis> rows = await db.AgentAnalyses.AsNoTracking()
            .Where(a => a.GroupId == groupId)
            .OrderByDescending(a => a.RequestedAt).ThenByDescending(a => a.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return TypedResults.Ok(rows.Select(AgentReads.Summary).ToList());
    }

    /// <summary><c>GET /api/analyses/{id}</c>: detalle con el resultado y, si sigue en el inbox, el prompt.</summary>
    public static async Task<Results<Ok<AgentAnalysisDetail>, ProblemHttpResult>> GetAsync(
        Guid id, JobFinderDbContext db, AgentPaths paths, CancellationToken cancellationToken)
    {
        AgentAnalysis? row = await db.AgentAnalyses.AsNoTracking().SingleOrDefaultAsync(a => a.Id == id, cancellationToken).ConfigureAwait(false);
        if (row is null)
        {
            return AgentProblems.NotFound(id);
        }

        string promptPath = Path.Combine(paths.InboxDir, $"{row.Id:D}.prompt.md");
        AgentAnalysisDetail detail = new(
            AgentReads.Summary(row),
            AgentReads.PromptTextIfAvailable(row, promptPath),
            AgentReads.Result(row));
        return TypedResults.Ok(detail);
    }

    /// <summary>
    /// <c>DELETE /api/analyses/{id}</c>: cancela un pendiente o borra un terminado (AGT-009). Siempre
    /// es acción explícita del usuario (AGT-006); el archivo del inbox, si todavía existe, se
    /// mueve a <c>archive/deleted/&lt;yyyy-MM&gt;/</c>. Si el <c>.done</c> llegó en carrera, el
    /// set completo también se mueve allí.
    /// </summary>
    public static async Task<Results<NoContent, ProblemHttpResult>> DeleteAsync(
        Guid id, JobFinderDbContext db, AgentPaths paths, TimeProvider clock, CancellationToken cancellationToken)
    {
        AgentAnalysis? row = await db.AgentAnalyses.SingleOrDefaultAsync(a => a.Id == id, cancellationToken).ConfigureAwait(false);
        if (row is null)
        {
            return AgentProblems.NotFound(id);
        }

        db.AgentAnalyses.Remove(row);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        AgentFileMoves.ToDeleted(row.Id, paths, clock);
        return TypedResults.NoContent();
    }

    /// <summary>
    /// <c>POST /api/analyses/{id}/paste</c>: pega el resultado del agente a mano (AGT-011). Misma
    /// validación de esquema que el watcher (AGT-003).
    /// </summary>
    public static async Task<Results<Ok<AgentAnalysisDetail>, ValidationProblem, ProblemHttpResult>> PasteAsync(
        Guid id,
        PasteResultRequest request,
        JobFinderDbContext db,
        ResultValidator validator,
        AgentPaths paths,
        TimeProvider clock,
        CancellationToken cancellationToken)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.Json))
        {
            return AgentProblems.Validation(new() { ["json"] = ["Pega el JSON del resultado."] });
        }

        AgentAnalysis? row = await db.AgentAnalyses.SingleOrDefaultAsync(a => a.Id == id, cancellationToken).ConfigureAwait(false);
        if (row is null)
        {
            return AgentProblems.NotFound(id);
        }

        if (row.Status != AgentAnalysisStatus.Pending)
        {
            return AgentProblems.StateConflict("El análisis ya no está pendiente.");
        }

        DateTimeOffset now = clock.GetUtcNow();
        ResultValidation validation = validator.Validate(request.Json);
        if (!validation.IsValid)
        {
            row.Status = AgentAnalysisStatus.Rejected;
            row.RejectedReason = validation.Reason;
            row.CompletedAt = now;
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            AgentFileMoves.ToRejected(row.Id, paths, clock, validation.Reason ?? string.Empty);
            return AgentProblems.Rejected(validation.Reason ?? "El resultado no pasó el esquema.");
        }

        row.Status = AgentAnalysisStatus.Completed;
        row.ResultJson = validation.NormalizedJson;
        row.CompletedAt = now;
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        AgentFileMoves.ToArchive(row.Id, paths, clock);

        AgentAnalysis saved = await db.AgentAnalyses.AsNoTracking().SingleAsync(a => a.Id == id, cancellationToken).ConfigureAwait(false);
        string promptPath = Path.Combine(paths.InboxDir, $"{saved.Id:D}.prompt.md");
        return TypedResults.Ok(new AgentAnalysisDetail(
            AgentReads.Summary(saved),
            AgentReads.PromptTextIfAvailable(saved, promptPath),
            AgentReads.Result(saved)));
    }

    /// <summary>
    /// <c>POST /api/analyses/{id}/reanalyze</c>: borra la fila previa y arranca un nuevo <c>Pending</c>
    /// para la misma combinación (AGT-005). El UI confirma antes de llamar.
    /// </summary>
    public static async Task<Results<Created<AgentAnalysisSummary>, ProblemHttpResult>> ReanalyzeAsync(
        Guid id,
        JobFinderDbContext db,
        IAgentBridge bridge,
        AgentPaths paths,
        TimeProvider clock,
        CancellationToken cancellationToken)
    {
        AgentAnalysis? previous = await db.AgentAnalyses.SingleOrDefaultAsync(a => a.Id == id, cancellationToken).ConfigureAwait(false);
        if (previous is null)
        {
            return AgentProblems.NotFound(id);
        }

        CreateAnalysisRequest request = new(previous.GroupId, previous.ProfileId);
        db.AgentAnalyses.Remove(previous);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        AgentFileMoves.ToDeleted(previous.Id, paths, clock);

        Results<Created<AgentAnalysisSummary>, Ok<AgentAnalysisSummary>, ValidationProblem, ProblemHttpResult> result =
            await CreateAsync(request, db, bridge, paths, clock, cancellationToken).ConfigureAwait(false);
        return result.Result switch
        {
            Created<AgentAnalysisSummary> created => created,
            Ok<AgentAnalysisSummary> ok => TypedResults.Created($"/api/analyses/{ok.Value!.Id}", ok.Value),
            ProblemHttpResult problem => problem,
            _ => AgentProblems.StateConflict("No se pudo re-analizar."),
        };
    }

    private static Dictionary<string, string[]>? Validate(CreateAnalysisRequest request)
    {
        Dictionary<string, string[]> errors = [];
        if (request.GroupId == Guid.Empty)
        {
            errors["groupId"] = ["Indica el grupo de la oferta."];
        }

        if (request.ProfileId == Guid.Empty)
        {
            errors["profileId"] = ["Indica el perfil con el que se analiza."];
        }

        return errors.Count > 0 ? errors : null;
    }

    private static async Task<List<JobPosting>> LoadPostingsAsync(JobFinderDbContext db, Guid groupId, CancellationToken cancellationToken)
    {
        List<string> rawPostings = await db.JobPostings.AsNoTracking()
            // AGT-010: snapshot al momento del pedido. No excluimos cerradas aquí: si el grupo
            // está vivo cuando el usuario pulsa Analizar, se incluye su estado tal cual.
            .Where(p => p.GroupId == groupId)
            .OrderBy(p => p.SourceId)
            .Select(p => p.Data)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        List<JobPosting> postings = new(rawPostings.Count);
        foreach (string raw in rawPostings)
        {
            JobPosting? parsed = JsonSerializer.Deserialize<JobPosting>(raw, ProfileJson.Options);
            if (parsed is not null)
            {
                postings.Add(parsed);
            }
        }

        return postings;
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
            // Best-effort; una limpieza periódica (futuro JF) barrerá los restos.
        }
    }

    private sealed record ProfileCursor(Guid Id, int CurrentVersion);
}
