# Arquitectura — JobFinder

Autoridad técnica del proyecto. Los skills la leen antes de implementar. El porqué de cada
decisión está en `docs/decisions.md`; aquí está el **qué** y el **cómo**.

---

## 1. Estructura de la solución

```
JobFinder.sln
src/
  JobFinder.Api/                     # Host: Minimal API, DI, OpenAPI, BackgroundServices
  JobFinder.Modules/                 # Módulos por vertical slice (un folder por módulo)
    Profiles/                        #   perfiles de búsqueda (wizard)
    Jobs/                            #   ejecución de búsqueda, elegibilidad, puntaje, duplicados
    Applications/                    #   postulaciones y seguimiento
    AgentBridge/                     #   prompt determinista ↔ resultado validado
  JobFinder.Persistence/             # DbContext EF Core, migraciones, configuraciones
  JobFinder.Sources.Abstractions/    # EL CONTRATO: IJobSource, JobPosting, clases base
  JobFinder.Sources/                 # Adaptadores concretos, uno por carpeta
  JobFinder.Web/                     # Angular
tests/
  JobFinder.Sources.ContractTests/   # Suite de contrato + fixtures grabados por fuente
  JobFinder.Modules.Tests/           # Unit + integración (Testcontainers)
agent/
  templates/                         # plantillas versionadas de prompt
  schemas/                           # esquemas JSON de salida
  inbox/  outbox/                    # (gitignored) intercambio con el agente
scripts/verify.ps1
docker-compose.yml
```

Dependencias permitidas (de arriba hacia abajo, nunca al revés):

```
Api → Modules → Persistence
Api → Sources → Sources.Abstractions
Modules → Sources.Abstractions        (Modules NUNCA referencia Sources concretos)
```

---

## 2. Puerto de fuentes de empleo (el contrato)

Vive en `JobFinder.Sources.Abstractions`. **Cambiarlo es nivel Contrato** (ADR + revisión
independiente).

```csharp
public interface IJobSource
{
    SourceDescriptor Descriptor { get; }
    IAsyncEnumerable<JobPosting> SearchAsync(SourceQuery query, CancellationToken ct);
}

public sealed record SourceDescriptor(
    string Id,                      // kebab-case estable: "himalayas", "greenhouse"
    string DisplayName,
    SourceCapabilities Capabilities, // [Flags] Keyword | LocationFilter | CompanyList | Salary | Seniority
    RateLimitPolicy RateLimit,       // ej. Remotive: 4/día
    Attribution? Attribution,        // texto + URL si los términos la exigen (Remote OK)
    Type? SettingsType);             // tipo de settings por fuente (el wizard genera el formulario)

public sealed record SourceQuery(
    IReadOnlyList<string> Keywords,
    IReadOnlyList<string> TitleTerms,
    string? CountryCode,             // ISO-3166 alfa-2 de residencia, ej. "CO"
    DateTimeOffset? PublishedSince,
    JsonElement? Settings);          // settings de la fuente para este perfil

public sealed record JobPosting(
    string SourceId, string ExternalId,
    string Title, string Company,
    Uri ApplyUrl, Uri? DetailUrl,
    string DescriptionText,          // texto plano, HTML ya removido
    WorkMode Mode,                   // Remote | Hybrid | Onsite | Unknown
    IReadOnlyList<string> AllowedCountries,  // ISO alfa-2; vacío = desconocido
    IReadOnlyList<string> AllowedRegions,    // "LATAM", "AMERICAS", "WORLDWIDE", "EUROPE"…
    SalaryRange? Salary,
    Seniority? Seniority,
    DateTimeOffset? PublishedAt,
    IReadOnlyDictionary<string, string> Extra);
```

### Reglas para todo adaptador

- **Desconocido es `null` o vacío, nunca una suposición.** Si la fuente no dice países, la lista
  queda vacía; la elegibilidad la decide el módulo `Jobs`, no el adaptador.
- `ApplyUrl` es la URL donde se aplica. Si la fuente da tanto la página del agregador como el
  formulario directo del ATS, va el directo en `ApplyUrl` y el otro en `DetailUrl`.
- Países normalizados a ISO alfa-2; regiones al vocabulario cerrado de `AllowedRegions`.
- HTML de descripciones convertido a texto plano en la abstracción, no en cada adaptador.
- El adaptador no filtra por perfil (más allá de lo que la API soporta en la query), no puntúa
  ni deduplica: eso es del módulo `Jobs`.
- Sin estado entre llamadas. Sin `HttpClient` propio: se recibe por `IHttpClientFactory`.

### Clases base

- `JsonApiSource<TResponse>`: el adaptador implementa `BuildRequest(SourceQuery)` y
  `Map(TResponse) → IEnumerable<JobPosting>`. Para Himalayas, Get on Board, Jobicy, Remotive…
- `AtsSource<TSettings>`: recorre la lista de empresas de los settings
  (`TSettings : IHasCompanyBoards`). Para Greenhouse, Lever, Ashby.

### Transversal (infraestructura, no del adaptador)

- Registro automático: todo `IJobSource` del ensamblado `JobFinder.Sources` se registra por
  escaneo; no hay lista a mano.
- `Microsoft.Extensions.Http.Resilience` con reintentos y timeout por fuente.
- Limitador por fuente derivado de `RateLimitPolicy`; caché de respuestas en memoria/DB para no
  pasar los límites gratuitos.
- `User-Agent` genérico del proyecto, sin datos personales.

### Suite de contrato

`JobSourceContractTests<TSource>` (clase base abstracta). Cada fuente hereda una clase de test
que apunta a su fixture `tests/JobFinder.Sources.ContractTests/Fixtures/<source-id>/*.json` y a un
`HttpMessageHandler` falso. Verifica, como mínimo:

1. Descriptor válido (`Id` kebab-case, `RateLimit` presente, atribución si `docs/sources.md` la exige).
2. Todo `JobPosting` tiene `ApplyUrl` absoluta `https`, `Title`, `Company`, `ExternalId` no vacíos.
3. `ExternalId` único dentro de la respuesta.
4. Países en ISO alfa-2 válido; regiones dentro del vocabulario.
5. `DescriptionText` sin etiquetas HTML.
6. Respuesta vacía → secuencia vacía, sin excepción. Respuesta malformada → excepción tipada
   `SourceResponseException`, nunca `NullReferenceException`.
7. Cancelación respetada.

Los tests **nunca** llaman a la red.

---

## 3. Puerto del agente

```csharp
public interface IAgentBridge
{
    Task<AgentRequestRef> ExportAsync(AgentRequest request, CancellationToken ct);   // escribe inbox
    IAsyncEnumerable<AgentResult> CollectAsync(CancellationToken ct);              // lee outbox validado
}
```

- El prompt se construye con plantillas versionadas en `agent/templates/` (`match.v1.md`…). Misma
  entrada → mismo texto → mismo `sha256`, que se guarda.
- La salida se valida contra `agent/schemas/<template>.schema.json`. Inválida → rechazada con el
  motivo; nunca se guarda a medias.
- Adaptador inicial: archivos (`inbox/{requestId}.prompt.md` ↔ `outbox/{requestId}.result.json`).

---

## 4. Módulos (vertical slices)

Cada caso de uso es una carpeta con su endpoint, request/response, handler y validación:

```
Modules/Applications/
  MarkApplied/   MarkAppliedEndpoint.cs  MarkAppliedRequest.cs  MarkAppliedHandler.cs
  ListStale/     ...
  ApplicationsModule.cs     # MapGroup("/api/applications") + registro DI
```

- Handlers usan `JobFinderDbContext` directamente. Lecturas con `AsNoTracking` y proyección.
- Validación de entrada con FluentValidation. Reglas que necesitan datos, en el handler.
- Errores HTTP como `ProblemDetails` (RFC 9457), con `type` estable por error.
- Reglas de negocio del módulo documentadas en `docs/rules/<módulo>.md`.
- IDs: `Guid` v7 (`Guid.CreateVersion7()`).
- Fechas: `DateTimeOffset` en UTC; la zona del usuario solo en la UI.
- El reloj se inyecta (`TimeProvider`) para testear "sin respuesta después de N días".

---

## 5. Persistencia

- PostgreSQL 17 en `docker-compose.yml`; cadena de conexión en `user-secrets`/`appsettings.Development.json`.
- EF Core code-first con migraciones en `JobFinder.Persistence/Migrations`.
- `jsonb` para settings por perfil/fuente y para `Extra`; `tsvector` generado sobre título + descripción.
- Las postulaciones guardan **snapshot** de la oferta (título, empresa, descripción, URLs) al aplicar.
- Borrado: archivar es `ArchivedAt`; eliminar es borrado real y solo por acción explícita.
- Migración que borra o transforma datos existentes = nivel **Contrato**.

---

## 6. Frontend (Angular)

- Standalone components, signals, `@ngrx/signals` SignalStore por feature.
- Estructura por feature: `profiles/`, `jobs/`, `applications/`, `agent/`, `shared/`.
- Cliente HTTP **generado** desde el OpenAPI de la API (ADR-005) en `src/app/api/` — nunca se edita
  a mano.
- Wizard de perfiles con formularios reactivos tipados; el paso de fuentes genera los campos desde
  el esquema de settings que expone la API por fuente.
- Tests de componentes y stores con el runner que trae el CLI de Angular.

---

## 7. Tests

| Tipo | Dónde | Qué |
|---|---|---|
| Contrato de fuentes | `Sources.ContractTests` | Suite de §2 por fuente, con fixtures |
| Unit | `Modules.Tests` | Elegibilidad, puntaje, duplicados, estados de postulación, prompt determinista |
| Integración | `Modules.Tests` (Testcontainers) | Endpoints + EF contra Postgres real |
| Frontend | `JobFinder.Web` | Stores, wizard, componentes clave |

- Un test por regla pedida, nombrado con el ID: `APP_003_marks_stale_after_21_days_without_change`.
- Bug: primero el test que falla, después el arreglo.
- Esperas asíncronas sin `Task.Delay` fijo: `TimeProvider` falso o sondeo con timeout.

---

## 8. Gate `verify`

`pwsh scripts/verify.ps1 [-Scope all|backend|frontend] [-Fast]`

- Exit `0` OK · `1` violación · `2` no pude verificar (falta herramienta, Docker apagado…).
- Backend: `dotnet build` (warnings como error en proyectos nuevos) + `dotnet test`
  (`-Fast` excluye integración con Testcontainers).
- Frontend: build + tests de Angular; cliente OpenAPI regenerado y sin diferencias.
- Lo que no existe aún se reporta como **omitido** con motivo; nunca se reporta como verde lo que
  no corrió.
