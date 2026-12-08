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

Vive en `JobFinder.Sources.Abstractions` como **contrato puro**: records, enums, `Regions`,
`CountryCodes` y las excepciones tipadas `SourceResponseException` y `SourceRateLimitedException`.
No tiene paquetes ni referencias (ADR-007). **Cambiarlo es nivel Contrato** (ADR + revisión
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
    Type? SettingsType,              // tipo de settings por fuente (el wizard genera el formulario)
    CachePolicy Cache,               // ADR-009: reuso sin llamar y antigüedad máxima de los términos
    StatusCheckPolicy? StatusCheck = null, // ADR-011: lotes y límite propio de la consulta de estado
    bool ListingIsComplete = false); // ADR-011: cada respuesta trae el listado entero (Remotive)

public sealed record CachePolicy(
    TimeSpan FreshFor,               // se reusa la última respuesta sin llamar (Remotive 6 h)
    TimeSpan? MaxAge);               // límite de los términos (Get on Board 24 h); null = sin límite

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
    IReadOnlyDictionary<string, string> Extra,
    DateTimeOffset? ExpiresAt = null);       // ADR-011: solo si la API lo da (Himalayas, Jobicy)

// ADR-011: capacidad opcional; solo la implementan fuentes con consulta de estado (Jobicy).
public interface IJobStatusSource : IJobSource
{
    Task<IReadOnlyDictionary<string, PostingStatus>> GetStatusesAsync(
        IReadOnlyCollection<string> externalIds, CancellationToken ct); // Open | Closed | Unknown
}

public sealed record StatusCheckPolicy(
    int BatchSize,                   // Jobicy: 100
    RateLimitPolicy RateLimit,       // límite propio (clave "<id>/status"), no el de la búsqueda
    bool AvoidMinuteZero);           // Jobicy: nunca en el minuto 00
```

Una oferta se da por cerrada solo con datos de la API (ADR-011): `ExpiresAt` vencido, `Closed` en la
consulta de estado, o ausencia en una respuesta de una fuente con `ListingIsComplete`. `Unknown` y la
ausencia en otras fuentes no cierran. Nunca se pide la página de la oferta.

### Reglas para todo adaptador

- **Desconocido es `null` o vacío, nunca una suposición.** Si la fuente no dice países, la lista
  queda vacía; la elegibilidad la decide el módulo `Jobs`, no el adaptador.
- `ApplyUrl` es la URL donde se aplica. Si la fuente da tanto la página del agregador como el
  formulario directo del ATS, va el directo en `ApplyUrl` y el otro en `DetailUrl`, salvo que el
  directo sea `http` y el del agregador `https`: entonces se invierten (`ApplyLinks.Choose`).
- Países normalizados a ISO alfa-2; regiones al vocabulario cerrado de `AllowedRegions`.
- HTML de descripciones convertido a texto plano en la clase base (AngleSharp), no en cada
  adaptador. Una etiqueta que llega **escapada** es contenido (`&lt;script&gt;` en "previene XSS"
  queda como `<script>` en el texto); solo una descripción escapada entera, sin etiquetas reales
  (Greenhouse), se decodifica y se convierte. Una mención sin cierre (`<ng-template>`, un
  `<script>` suelto) también es contenido.
- Una oferta inválida (o `null`) se descarta en la clase base y queda en el log; un `ExternalId`
  repetido conserva la primera (SRC-008). Lo inverosímil se quita y queda desconocido (SRC-001):
  salario negativo o con mínimo mayor que máximo, moneda que no es código de 3 letras, fecha de
  publicación anterior a 2000 o más de un día en el futuro, valores de enum que no existen.
  Título y empresa quedan sin etiquetas ni entidades.
- De una búsqueda solo salen `SourceResponseException`, `SourceRateLimitedException` o la
  cancelación del llamador: la clase base traduce cualquier otra falla (timeout, circuito abierto,
  cuerpo ilegible, settings inválidos, error del adaptador) a `SourceResponseException` (SRC-006).
- El adaptador no filtra por perfil (más allá de lo que la API soporta en la query), no puntúa
  ni deduplica: eso es del módulo `Jobs`.
- Sin estado entre llamadas. **Sin HTTP propio:** el adaptador recibe solo `SourceDependencies` y
  toda llamada sale por la clase base; así el límite y el `User-Agent` no se pueden saltar (test).

### Clases base

Viven en `JobFinder.Sources`. Hacen el HTTP, deserializan, limpian HTML y validan cada oferta
(ADR-007).

- `JsonApiSource<TResponse>`: el adaptador implementa `BuildRequest(SourceQuery)` y
  `Map(TResponse) → IEnumerable<JobPosting>`. Para Himalayas, Get on Board, Jobicy, Remotive…
- `AtsSource<TSettings, TResponse>`: recorre la lista de empresas de los settings
  (`TSettings : IHasCompanyBoards`) con una petición por tablero; `TResponse` es la forma de la
  respuesta de cada ATS. Para Greenhouse, Lever, Ashby.

### Transversal (infraestructura, no del adaptador)

- Registro automático: todo `IJobSource` del ensamblado `JobFinder.Sources` se registra por
  escaneo; no hay lista a mano.
- **Cliente HTTP compartido:**
  - un solo cliente con nombre, `job-sources`, con `AddStandardResilienceHandler`: reintentos que
    respetan `Retry-After` y timeouts, con **un circuito por dominio** (`SelectPipelineByAuthority`)
    para que una fuente caída no corte a las demás;
  - la clase base marca cada petición con el id de la fuente (`HttpRequestMessage.Options`); una
    petición sin esa marca se rechaza.
- **Limitador por fuente:**
  - deriva de `RateLimitPolicy(Permits, Window)`: ventana fija con `TimeProvider`;
  - `RateLimitHandler` va **dentro** de la resiliencia, así cada intento cuenta;
  - sin cupo lanza `SourceRateLimitedException`, sin esperar ni reintentar;
  - un `429` de la fuente también es `SourceRateLimitedException` (con su `Retry-After`, en segundos
    o fecha): no se reintenta, no cuenta como falla del circuito y **bloquea la fuente** en el
    limitador hasta que pase esa espera;
  - el estado (ventana y bloqueo) se guarda por el puerto `ISourceRateLimitStore` de
    `Sources.Abstractions`, implementado en `Persistence` (`source_rate_limits`). El limitador manda
    en memoria y escribe cada cambio antes de dejar salir la llamada; **si no puede guardar, la
    llamada no sale** (ADR-009).
- **Caché de respuestas:** no es del contrato ni de la clase base. Lo lleva el módulo `Jobs` con
  las ofertas ya validadas, según la `CachePolicy` de cada fuente, y retira lo que pase de `MaxAge`
  (ADR-009).
- **`User-Agent`:** `JobFinder/0.1`, en `SourcesOptions` (sección `Sources`), validado al
  arrancar (`ValidateOnStart`): solo tokens `Nombre/versión`, sin comentarios, correos, URL ni
  dominios; `RateLimitHandler` lo impone en cada intento,
  aunque el adaptador ponga otro.

### Suite de contrato

`JobSourceContractTests<TSource>` (clase base abstracta). Cada fuente hereda una clase de test
que apunta a su fixture `tests/JobFinder.Sources.ContractTests/Fixtures/<source-id>/*.json` y a un
`HttpMessageHandler` falso. Las comprobaciones 2 a 4 miran lo que entrega el adaptador **antes**
de la validación de la base (que descartaría o limpiaría el error). Verifica, como mínimo:

1. Descriptor válido (`Id` kebab-case, `RateLimit` presente, atribución si `docs/sources.md` la exige).
2. Todo `JobPosting` tiene `ApplyUrl` absoluta `https`, `Title`, `Company`, `ExternalId` no vacíos.
3. `ExternalId` único dentro de la respuesta.
4. Países en ISO alfa-2 válido; regiones dentro del vocabulario.
5. `DescriptionText` sin marcado HTML sin convertir (etiqueta abierta y cerrada, `br`, Word,
   `<?xml`, o etiqueta que quedó escapada como `&lt;p&gt;`). Una mención suelta como `<script>`
   es contenido y no cuenta, igual que el marcado que la fuente mandó escapado como contenido
   (se compara con la descripción original del adaptador).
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

- El prompt se construye con plantillas versionadas en `agent/templates/<template>.v<N>.md`
  (`match.v1.md`…). Misma entrada → mismo texto → mismo `sha256`, que se guarda.
- La salida se valida contra `agent/schemas/<template>.v<N>.schema.json`. Inválida → rechazada con
  el motivo; nunca se guarda a medias.
- El esquema del perfil (`agent/schemas/profile.v<N>.schema.json`) se **genera** desde el record
  `ProfileDefinition` y un test exige que el archivo coincida; `schemaVersion` sube solo con cambios
  incompatibles y los esquemas anteriores se conservan (ADR-008).
- Los artefactos del agente (`<template>.v<N>.md` y `<template>.v<N>.schema.json`) se versionan con
  el mismo patrón que el perfil: el esquema se genera desde un record (test
  `AGT_002_schema_matches_generated`), un bump de plantilla o esquema conserva los archivos
  anteriores, los análisis guardados conservan su `template_version` y nunca se re-interpretan, y
  un bump es nivel Contrato (ADR-012). No hay conversión automática entre versiones: el camino
  para obtener una nueva lectura es re-analizar.
- Adaptador inicial: archivos. Selrole escribe `inbox/{id}.prompt.md` con rutas absolutas; el
  agente escribe `outbox/{id}.result.json` y, al terminar, `outbox/{id}.done` (archivo vacío)
  como señal de fin. Un `BackgroundService` (`FileSystemWatcher` + barrido periódico + al
  arrancar) procesa solo los resultados con su `.done` hermano y mueve inbox+result+.done a
  `agent/archive/<yyyy-MM>/` o, si la validación falla, a `agent/rejected/<yyyy-MM>/` con un
  `.error.txt` al lado (ADR-012).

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

- PostgreSQL 18 (`postgres:18.7-alpine`) en `docker-compose.yml`, escuchando solo en
  `127.0.0.1:5434` con auth `trust`: base local de un único usuario, sin contraseñas en el repo.
  Los tests usan la misma etiqueta (`tests/JobFinder.Modules.Tests/Infrastructure/PostgresImage.cs`).
- Cadena de conexión `ConnectionStrings:JobFinder` en `appsettings.json`; para apuntar a otra base,
  `dotnet user-secrets` o variable de entorno (nunca una contraseña en archivos versionados).
- Migraciones: `dotnet ef migrations add <Nombre> --project src/JobFinder.Persistence --output-dir Migrations`
  y `dotnet ef database update --project src/JobFinder.Persistence` (herramienta local en `dotnet-tools.json`).
  Historial en `__ef_migrations_history`. Las migraciones son código generado (`.editorconfig`).
- EF Core code-first con migraciones en `JobFinder.Persistence/Migrations`.
- `jsonb` para settings por perfil/fuente y para `Extra`; `tsvector` generado sobre título + descripción.
- Las postulaciones guardan **snapshot** de la oferta al aplicar, según el `CachePolicy` de la fuente
  (ADR-010): completo si la fuente no fija `MaxAge`; si lo fija, solo título y empresa confirmados
  por el usuario, enlace y fecha, y el resto se lee vivo mientras la oferta esté vigente. Apuntan al
  grupo (`group_id`), sin FK a `job_postings`; el retiro de JF-005 nunca las toca.
- **Perfiles versionados (ADR-008):** cada versión es un snapshot inmutable de la definición
  completa en `jsonb` (`search_profile_versions`, con `schema_version`); nunca se actualiza. Búsquedas
  y postulaciones apuntan a `(perfil, versión)`.
- Borrado: archivar es `ArchivedAt`; eliminar es borrado real y solo por acción explícita.
- Migración que borra o transforma datos existentes = nivel **Contrato**.

---

## 6. Frontend (Angular)

- Angular 22, standalone, zoneless, `strict` + `strictTemplates`, `OnPush` obligatorio (lint).
  Dependencias con `inject()`.
- UI: **Angular Material** (Material 3) para componentes + **Tailwind 4** para layout y utilidades
  (ADR-006). El tema vive en `src/material-theme.scss`; Tailwind en `src/styles.css`. Para ajustar un
  componente de Material se usan sus mixins `mat.<componente>-overrides`, no utilidades de Tailwind.
- **Paleta Selrole** (marca visible del producto; el código sigue como `JobFinder`): tokens
  `--selrole-*` en `src/styles.css`, con modo oscuro por `data-theme="dark"` en `<html>`. Material
  toma sus colores de esos tokens (`mat.theme-overrides` en `material-theme.scss`) y Tailwind los
  expone como utilidades (`bg-surface`, `text-fg-secondary`, `bg-success/15`…). Nunca colores fijos
  de Tailwind (`text-green-700`) ni hex en componentes. `*-solid` es el relleno con texto blanco
  (contraste AA); `text-muted` solo para deshabilitado. `ThemeStore` (`shared/`) cambia y recuerda
  el modo; sin preferencia guardada sigue la del sistema.
  Los tokens `*-ink` (`text-success-ink`, `text-error-ink`…) son para **texto** semántico; el color
  base, para bordes y fondos. `npm run theme:check` (lo corre `verify`) exige AA en ambos temas para
  los pares de tokens que la app usa como texto y que Material tome sus colores de la paleta.
- La app **no carga la fuente Material Icons**: donde Material pondría un ícono de fuente (por
  ejemplo el stepper) se usan plantillas propias (`matStepperIcon`) o texto.
- Interfaz en español: `LOCALE_ID` `es` (fechas y números con `DatePipe`/`DecimalPipe`).
- Alias de importación en `tsconfig.json`: `@api/*` → cliente generado, `@shared/*` → `src/app/shared`.
- Los vocabularios cerrados (países ISO, regiones) los da la API (`GET /api/profiles/catalog`); el
  frontend solo los traduce, no los copia.
- Estado con `@ngrx/signals` SignalStore por feature; los stores llaman al cliente generado, nunca a
  `HttpClient` directo.
- Estructura por feature: `profiles/`, `jobs/`, `applications/`, `agent/`, `shared/`.
- Cliente HTTP **generado** con ng-openapi-gen desde `openapi/jobfinder-api.json` (ADR-005), en
  `src/app/api/generated/` — nunca se edita a mano. `npm run generate` lo regenera;
  `npm run api:check` falla si no coincide con el OpenAPI (lo corre `verify`).
- En desarrollo la web llama a la API por el proxy (`proxy.conf.json` → `http://localhost:5080`);
  sin CORS.
- Wizard de perfiles con formularios reactivos tipados; el paso de fuentes genera los campos desde
  el esquema de settings que expone la API por fuente.
- Tests con Vitest (builder `@angular/build:unit-test`); cobertura excluye lo generado.
- Versiones exactas (`.npmrc` `save-exact`), Node fijado en `.nvmrc` y `engines`.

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
- Runner: Microsoft.Testing.Platform (`global.json`) con xUnit v3 y AwesomeAssertions.
  `dotnet test --solution JobFinder.slnx`. Los tests que necesitan Docker llevan
  `[Trait("Category", "Integration")]`.
- `CA1707` está desactivado solo en `tests/` para permitir nombres con el ID de la regla.
- `tests/JobFinder.Architecture.Tests` vigila las dependencias de §1 leyendo los `.csproj`.

---

## 8. Gate `verify`

`pwsh scripts/verify.ps1 [-Scope all|backend|frontend] [-Fast]`

- Exit `0` OK · `1` violación · `2` no pude verificar (falta herramienta, Docker apagado…).
- Backend: `dotnet restore --locked-mode` (NuGetAudit) → `dotnet build` (warnings como error; exporta
  `openapi/jobfinder-api.json`) → `dotnet test` (`-Fast` excluye `Category=Integration`). Si Docker
  no responde y no se pasó `-Fast`, el resultado es exit 2.
- Frontend: ESLint (`--max-warnings 0`) → Prettier → cliente OpenAPI al día → `ng build` → `ng test`.
- Exit 8 de Microsoft.Testing.Platform (un proyecto sin tests) se acepta con nota visible.
- Lo que no existe aún se reporta como **omitido** con motivo; nunca se reporta como verde lo que
  no corrió.
