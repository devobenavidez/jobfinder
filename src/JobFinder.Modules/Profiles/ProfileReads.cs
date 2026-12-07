using JobFinder.Modules.Profiles.Definition;
using JobFinder.Persistence;
using JobFinder.Persistence.Profiles;
using Microsoft.EntityFrameworkCore;

namespace JobFinder.Modules.Profiles;

/// <summary>Lecturas compartidas por los casos de uso.</summary>
internal static class ProfileReads
{
    public static async Task<ProfileDetail?> DetailAsync(JobFinderDbContext db, Guid id, CancellationToken cancellationToken)
    {
        var row = await db.SearchProfiles.AsNoTracking()
            .Where(p => p.Id == id)
            .Select(p => new
            {
                Profile = p,
                Definition = p.Versions.Where(v => v.Number == p.CurrentVersion).Select(v => v.Definition).Single(),
            })
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        return row is null ? null : Detail(row.Profile, row.Definition);
    }

    public static ProfileDetail Detail(SearchProfile profile, string definition) =>
        new(profile.Id, profile.CurrentVersion, profile.CreatedAt, profile.UpdatedAt, profile.ArchivedAt, ProfileDefinitions.FromJson(definition));

    public static ProfileSummary Summary(SearchProfile profile) =>
        new(profile.Id, profile.Name, profile.CurrentVersion, profile.ArchivedAt is not null, profile.CreatedAt, profile.UpdatedAt);

    /// <summary>¿Hay otro perfil activo con ese nombre? (PRF-004)</summary>
    public static Task<bool> NameTakenAsync(JobFinderDbContext db, string name, Guid? except, CancellationToken cancellationToken)
    {
        string key = SearchProfile.KeyOf(name);
        return db.SearchProfiles.AnyAsync(p => p.NameKey == key && p.ArchivedAt == null && p.Id != except, cancellationToken);
    }
}
