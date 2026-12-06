using System.Text.Json.Serialization;

namespace JobFinder.Sources.GetOnBoard;

/// <summary>
/// Respuesta de <c>GET /api/v0/search/jobs</c> (https://getonbrd.com/doc/openapi.yaml), con
/// <c>expand=["company","seniority","modality"]</c>.
/// </summary>
/// <param name="Data">Ofertas de la página.</param>
/// <param name="Meta">Paginación.</param>
public sealed record GetOnBoardResponse(IReadOnlyList<GetOnBoardJob?>? Data, GetOnBoardMeta? Meta);

/// <summary>Paginación de la respuesta.</summary>
/// <param name="Page">Página actual.</param>
/// <param name="PerPage">Ofertas por página.</param>
/// <param name="TotalPages">Total de páginas.</param>
public sealed record GetOnBoardMeta(
    int? Page,
    [property: JsonPropertyName("per_page")] int? PerPage,
    [property: JsonPropertyName("total_pages")] int? TotalPages);

/// <summary>Una oferta en formato JSON:API.</summary>
/// <param name="Id">Slug de la oferta; id estable.</param>
/// <param name="Attributes">Datos de la oferta.</param>
/// <param name="Links">Enlaces; <c>public_url</c> es la página de la oferta.</param>
public sealed record GetOnBoardJob(string? Id, GetOnBoardJobAttributes? Attributes, GetOnBoardLinks? Links);

/// <summary>Enlaces de la oferta.</summary>
/// <param name="PublicUrl">Página pública de la oferta; los términos exigen enlazarla y aplicar ahí.</param>
public sealed record GetOnBoardLinks([property: JsonPropertyName("public_url")] string? PublicUrl);

/// <summary>Atributos de la oferta. Las secciones de texto vienen en HTML.</summary>
/// <param name="Title">Título.</param>
/// <param name="Description">Requisitos (su título va en <paramref name="DescriptionHeadline"/>).</param>
/// <param name="DescriptionHeadline">Título de la sección de requisitos.</param>
/// <param name="Projects">Sobre el proyecto o la empresa.</param>
/// <param name="Functions">Funciones.</param>
/// <param name="FunctionsHeadline">Título de la sección de funciones.</param>
/// <param name="Benefits">Beneficios.</param>
/// <param name="BenefitsHeadline">Título de la sección de beneficios.</param>
/// <param name="Desirable">Deseables.</param>
/// <param name="DesirableHeadline">Título de la sección de deseables.</param>
/// <param name="RemoteModality"><c>fully_remote</c>, <c>remote_local</c>, <c>temporarily_remote</c>, <c>hybrid</c> o <c>no_remote</c>.</param>
/// <param name="Countries">Nombres de país (en inglés con <c>lang=en</c>); en las remotas trae <c>"Remote"</c>.</param>
/// <param name="CategoryName">Categoría.</param>
/// <param name="MinSalary">Mínimo; USD por mes según la convención de Get on Board.</param>
/// <param name="MaxSalary">Máximo; USD por mes según la convención de Get on Board.</param>
/// <param name="PublishedAt">Segundos Unix de publicación.</param>
/// <param name="Modality">Modalidad de contrato expandida.</param>
/// <param name="Seniority">Seniority expandida.</param>
/// <param name="Company">Empresa expandida.</param>
public sealed record GetOnBoardJobAttributes(
    string? Title,
    string? Description,
    [property: JsonPropertyName("description_headline")] string? DescriptionHeadline,
    string? Projects,
    string? Functions,
    [property: JsonPropertyName("functions_headline")] string? FunctionsHeadline,
    string? Benefits,
    [property: JsonPropertyName("benefits_headline")] string? BenefitsHeadline,
    string? Desirable,
    [property: JsonPropertyName("desirable_headline")] string? DesirableHeadline,
    [property: JsonPropertyName("remote_modality")] string? RemoteModality,
    IReadOnlyList<string?>? Countries,
    [property: JsonPropertyName("category_name")] string? CategoryName,
    [property: JsonPropertyName("min_salary")] decimal? MinSalary,
    [property: JsonPropertyName("max_salary")] decimal? MaxSalary,
    [property: JsonPropertyName("published_at")] long? PublishedAt,
    GetOnBoardRelation<GetOnBoardKeyed>? Modality,
    GetOnBoardRelation<GetOnBoardKeyed>? Seniority,
    GetOnBoardRelation<GetOnBoardCompany>? Company);

/// <summary>Relación JSON:API: <c>{ "data": { "id", "type", "attributes" } }</c>.</summary>
/// <typeparam name="TAttributes">Atributos del recurso expandido.</typeparam>
/// <param name="Data">Recurso relacionado.</param>
public sealed record GetOnBoardRelation<TAttributes>(GetOnBoardResource<TAttributes>? Data);

/// <summary>Recurso relacionado; <paramref name="Attributes"/> solo viene si se expandió.</summary>
/// <typeparam name="TAttributes">Atributos del recurso.</typeparam>
/// <param name="Attributes">Atributos.</param>
public sealed record GetOnBoardResource<TAttributes>(TAttributes? Attributes);

/// <summary>Referencia con clave estable (seniority, modalidad).</summary>
/// <param name="Name">Nombre localizado.</param>
/// <param name="LocaleKey">Clave estable: <c>junior</c>, <c>semi_senior</c>, <c>senior</c>, <c>expert</c>, <c>full_time</c>…</param>
public sealed record GetOnBoardKeyed(string? Name, [property: JsonPropertyName("locale_key")] string? LocaleKey);

/// <summary>Empresa expandida.</summary>
/// <param name="Name">Nombre.</param>
public sealed record GetOnBoardCompany(string? Name);
