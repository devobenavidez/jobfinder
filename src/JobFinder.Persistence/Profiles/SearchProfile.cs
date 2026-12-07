namespace JobFinder.Persistence.Profiles;

/// <summary>
/// Perfil de búsqueda (JF-004, ADR-008). Solo lleva lo necesario para listar y para el índice único
/// de nombres activos; la definición vive en sus versiones.
/// </summary>
public sealed class SearchProfile
{
    public Guid Id { get; set; }

    /// <summary>Nombre de la versión vigente.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Nombre normalizado (minúsculas, sin espacios en los extremos) para PRF-004.</summary>
    public string NameKey { get; set; } = string.Empty;

    public int CurrentVersion { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    /// <summary><c>null</c> = activo (PRF-005).</summary>
    public DateTimeOffset? ArchivedAt { get; set; }

    public List<SearchProfileVersion> Versions { get; } = [];

    /// <summary>Clave de unicidad de un nombre.</summary>
    public static string KeyOf(string name) => (name ?? string.Empty).Trim().ToLowerInvariant();
}

/// <summary>Snapshot inmutable de una versión del perfil: nunca se actualiza (PRF-003, ADR-008).</summary>
public sealed class SearchProfileVersion
{
    public Guid ProfileId { get; set; }

    public int Number { get; set; }

    public int SchemaVersion { get; set; }

    /// <summary>Definición completa en JSON (<c>jsonb</c>), ya normalizada.</summary>
    public string Definition { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }
}
