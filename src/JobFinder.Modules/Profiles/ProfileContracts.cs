using JobFinder.Modules.Profiles.Definition;

namespace JobFinder.Modules.Profiles;

/// <summary>Perfil en una lista.</summary>
public sealed record ProfileSummary(Guid Id, string Name, int CurrentVersion, bool Archived, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

/// <summary>Perfil con la definición de su versión vigente.</summary>
public sealed record ProfileDetail(
    Guid Id,
    int CurrentVersion,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? ArchivedAt,
    ProfileDefinition Definition);

/// <summary>Resultado de editar: <paramref name="VersionCreated"/> es falso si no hubo cambios (PRF-003).</summary>
public sealed record UpdateProfileResponse(ProfileDetail Profile, bool VersionCreated);

/// <summary>Una versión del perfil, con los campos que cambiaron respecto de la anterior (PRF-007).</summary>
public sealed record ProfileVersionItem(
    int Number,
    int SchemaVersion,
    DateTimeOffset CreatedAt,
    IReadOnlyList<string> ChangedFields,
    ProfileDefinition Definition);
