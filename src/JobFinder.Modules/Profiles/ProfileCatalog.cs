namespace JobFinder.Modules.Profiles;

/// <summary>Vocabularios cerrados que acepta la definición del perfil (PRF-002), tomados del código.</summary>
/// <param name="Countries">Códigos ISO 3166-1 alfa-2 (<c>CountryCodes</c>), en orden.</param>
/// <param name="Regions">Regiones (<c>Regions</c>), en orden.</param>
public sealed record ProfileCatalog(IReadOnlyList<string> Countries, IReadOnlyList<string> Regions);
