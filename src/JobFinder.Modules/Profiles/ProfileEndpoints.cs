using JobFinder.Modules.Profiles.Definition;
using JobFinder.Persistence;
using JobFinder.Persistence.Profiles;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace JobFinder.Modules.Profiles;

/// <summary>Casos de uso de perfiles (JF-004). Un método por caso; el mapeo está en <see cref="ProfilesModule"/>.</summary>
internal static class ProfileEndpoints
{
    /// <summary>Crea un perfil en versión 1 (PRF-001, PRF-002, PRF-004).</summary>
    public static async Task<Results<Created<ProfileDetail>, ValidationProblem, ProblemHttpResult>> CreateAsync(
        ProfileDefinition definition, JobFinderDbContext db, ProfileDefinitionValidator validator, TimeProvider clock, CancellationToken cancellationToken)
    {
        ProfileDefinition normalized = ProfileDefinitions.Normalize(definition);
        if (ProfileProblems.Check(validator, normalized) is { } errors)
        {
            return ProfileProblems.Validation(errors);
        }

        if (await ProfileReads.NameTakenAsync(db, normalized.Name, except: null, cancellationToken).ConfigureAwait(false))
        {
            return ProfileProblems.NameTaken(normalized.Name);
        }

        DateTimeOffset now = clock.GetUtcNow();
        var profile = new SearchProfile
        {
            Id = Guid.CreateVersion7(now),
            Name = normalized.Name,
            NameKey = SearchProfile.KeyOf(normalized.Name),
            CurrentVersion = 1,
            CreatedAt = now,
            UpdatedAt = now,
        };
        string json = ProfileDefinitions.ToJson(normalized);
        profile.Versions.Add(new SearchProfileVersion { Number = 1, SchemaVersion = normalized.SchemaVersion, Definition = json, CreatedAt = now });
        db.SearchProfiles.Add(profile);
        if (!await SaveAsync(db, cancellationToken).ConfigureAwait(false))
        {
            return ProfileProblems.NameTaken(normalized.Name);
        }

        return TypedResults.Created($"/api/profiles/{profile.Id}", ProfileReads.Detail(profile, json));
    }

    /// <summary>Edita: crea la versión siguiente solo si la definición cambió (PRF-003).</summary>
    public static async Task<Results<Ok<UpdateProfileResponse>, ValidationProblem, ProblemHttpResult>> UpdateAsync(
        Guid id, ProfileDefinition definition, JobFinderDbContext db, ProfileDefinitionValidator validator, TimeProvider clock, CancellationToken cancellationToken)
    {
        ProfileDefinition normalized = ProfileDefinitions.Normalize(definition);
        if (ProfileProblems.Check(validator, normalized) is { } errors)
        {
            return ProfileProblems.Validation(errors);
        }

        SearchProfile? profile = await db.SearchProfiles.SingleOrDefaultAsync(p => p.Id == id, cancellationToken).ConfigureAwait(false);
        if (profile is null)
        {
            return ProfileProblems.NotFound(id);
        }

        string current = await db.SearchProfileVersions.AsNoTracking()
            .Where(v => v.ProfileId == id && v.Number == profile.CurrentVersion)
            .Select(v => v.Definition)
            .SingleAsync(cancellationToken)
            .ConfigureAwait(false);
        if (ProfileDefinitions.AreEqual(ProfileDefinitions.Normalize(ProfileDefinitions.FromJson(current)), normalized))
        {
            return TypedResults.Ok(new UpdateProfileResponse(ProfileReads.Detail(profile, current), VersionCreated: false));
        }

        if (profile.ArchivedAt is null
            && await ProfileReads.NameTakenAsync(db, normalized.Name, except: id, cancellationToken).ConfigureAwait(false))
        {
            return ProfileProblems.NameTaken(normalized.Name);
        }

        DateTimeOffset now = clock.GetUtcNow();
        string json = ProfileDefinitions.ToJson(normalized);
        int number = profile.CurrentVersion + 1;
        db.SearchProfileVersions.Add(new SearchProfileVersion { ProfileId = id, Number = number, SchemaVersion = normalized.SchemaVersion, Definition = json, CreatedAt = now });
        profile.CurrentVersion = number;
        profile.Name = normalized.Name;
        profile.NameKey = SearchProfile.KeyOf(normalized.Name);
        profile.UpdatedAt = now;
        if (!await SaveAsync(db, cancellationToken).ConfigureAwait(false))
        {
            return ProfileProblems.NameTaken(normalized.Name);
        }

        return TypedResults.Ok(new UpdateProfileResponse(ProfileReads.Detail(profile, json), VersionCreated: true));
    }

    /// <summary>Perfil con su definición vigente.</summary>
    public static async Task<Results<Ok<ProfileDetail>, ProblemHttpResult>> GetAsync(Guid id, JobFinderDbContext db, CancellationToken cancellationToken) =>
        await ProfileReads.DetailAsync(db, id, cancellationToken).ConfigureAwait(false) is { } detail
            ? TypedResults.Ok(detail)
            : ProfileProblems.NotFound(id);

    /// <summary>Activos por nombre; con <paramref name="includeArchived"/>, también los archivados (PRF-005).</summary>
    public static async Task<Ok<List<ProfileSummary>>> ListAsync(JobFinderDbContext db, CancellationToken cancellationToken, bool includeArchived = false)
    {
        List<SearchProfile> profiles = await db.SearchProfiles.AsNoTracking()
            .Where(p => includeArchived || p.ArchivedAt == null)
            .OrderBy(p => p.NameKey).ThenBy(p => p.CreatedAt)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return TypedResults.Ok(profiles.Select(ProfileReads.Summary).ToList());
    }

    /// <summary>Versiones en orden, con los campos que cambiaron respecto de la anterior (PRF-007).</summary>
    public static async Task<Results<Ok<List<ProfileVersionItem>>, ProblemHttpResult>> ListVersionsAsync(Guid id, JobFinderDbContext db, CancellationToken cancellationToken)
    {
        List<SearchProfileVersion> versions = await db.SearchProfileVersions.AsNoTracking()
            .Where(v => v.ProfileId == id)
            .OrderBy(v => v.Number)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        if (versions.Count == 0)
        {
            return ProfileProblems.NotFound(id);
        }

        var items = new List<ProfileVersionItem>(versions.Count);
        ProfileDefinition? previous = null;
        foreach (SearchProfileVersion version in versions)
        {
            ProfileDefinition definition = ProfileDefinitions.FromJson(version.Definition);
            IReadOnlyList<string> changed = previous is null ? [] : ProfileDefinitions.ChangedFields(previous, definition);
            items.Add(new ProfileVersionItem(version.Number, version.SchemaVersion, version.CreatedAt, changed, definition));
            previous = definition;
        }

        return TypedResults.Ok(items);
    }

    /// <summary>Archiva: deja de usarse en búsquedas y conserva sus versiones (PRF-005). Idempotente.</summary>
    public static async Task<Results<Ok<ProfileSummary>, ProblemHttpResult>> ArchiveAsync(Guid id, JobFinderDbContext db, TimeProvider clock, CancellationToken cancellationToken)
    {
        SearchProfile? profile = await db.SearchProfiles.SingleOrDefaultAsync(p => p.Id == id, cancellationToken).ConfigureAwait(false);
        if (profile is null)
        {
            return ProfileProblems.NotFound(id);
        }

        if (profile.ArchivedAt is null)
        {
            profile.ArchivedAt = clock.GetUtcNow();
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return TypedResults.Ok(ProfileReads.Summary(profile));
    }

    /// <summary>Desarchiva, salvo que el nombre choque con otro activo (PRF-005).</summary>
    public static async Task<Results<Ok<ProfileSummary>, ProblemHttpResult>> UnarchiveAsync(Guid id, JobFinderDbContext db, CancellationToken cancellationToken)
    {
        SearchProfile? profile = await db.SearchProfiles.SingleOrDefaultAsync(p => p.Id == id, cancellationToken).ConfigureAwait(false);
        if (profile is null)
        {
            return ProfileProblems.NotFound(id);
        }

        if (profile.ArchivedAt is not null)
        {
            if (await ProfileReads.NameTakenAsync(db, profile.Name, except: id, cancellationToken).ConfigureAwait(false))
            {
                return ProfileProblems.NameTaken(profile.Name);
            }

            profile.ArchivedAt = null;
            if (!await SaveAsync(db, cancellationToken).ConfigureAwait(false))
            {
                return ProfileProblems.NameTaken(profile.Name);
            }
        }

        return TypedResults.Ok(ProfileReads.Summary(profile));
    }

    /// <summary>Guarda; <c>false</c> si chocó con el índice único de nombres activos.</summary>
    private static async Task<bool> SaveAsync(JobFinderDbContext db, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (DbUpdateException ex) when (ProfileProblems.IsNameConflict(ex))
        {
            return false;
        }
    }
}
