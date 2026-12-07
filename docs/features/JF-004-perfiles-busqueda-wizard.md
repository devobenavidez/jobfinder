# JF-004 — Perfiles de búsqueda y wizard

- **Nivel:** Feature — hay decisiones por tomar (contenido del perfil, versionado, esquema), riesgo
  medio sin disparadores de Contrato (aún no hay consumidores del esquema ni datos que migrar) y
  son varias sesiones en backend y frontend. Requiere ADR por el esquema y el versionado.
- **Estado:** Cerrado
- **Fecha:** 2026-12-06
- **Módulos:** Profiles | Web
- **ADRs:** ADR-008 (esquema generado desde el código, `schemaVersion` y versiones como snapshots)

---

## 1. Qué se pidió

### Problema
Hay que definir perfiles de búsqueda que digan qué ofertas buscar y cómo puntuarlas, y poder tener
varios a la vez (por ejemplo ".NET", "Angular", ".NET + Angular", "Arquitecto de software").

### Comportamiento esperado
- Crear un perfil con un wizard: palabras clave, términos de título, palabras a excluir, idioma de
  las ofertas, ventana de publicación ("últimos N días"), país de residencia, regiones aceptadas,
  modalidad, seniority, salario mínimo y moneda, fuentes a usar, días para "sin respuesta"
  (por defecto 21), nombre y etiqueta del CV asociado.
- Tener varios perfiles activos a la vez.
- Editar un perfil con el mismo wizard pre-llenado; guardar crea una versión nueva solo si algo
  cambió, y la anterior se conserva intacta.
- Ver las versiones anteriores de un perfil (solo lectura, con fecha y qué cambió).
- Duplicar: crear un perfil nuevo a partir de la **versión actual** de otro (wizard pre-llenado,
  otro nombre, empieza en versión 1); el original no cambia.
- Archivar un perfil (deja de usarse en búsquedas, se conserva con sus versiones) y desarchivarlo.
- El perfil se define con un JSON Schema versionado, y el wizard acepta un estado pre-llenado y puede
  abrirse directo en el resumen (lo usará JF-014).

### Reglas
- **PRF-001** — Para guardar un perfil son obligatorios el nombre, al menos una palabra clave o un
  término de título, y el país de residencia. Lo demás es opcional, y opcional significa que no
  filtra.
- **PRF-002** — Los valores cerrados se validan: país de residencia en ISO 3166-1 alfa-2, regiones
  del vocabulario de `Regions`, fuentes que existen en el sistema, modalidad y seniority de sus
  listas, idioma en ISO 639-1, moneda del salario mínimo en ISO 4217 (obligatoria si hay salario
  mínimo, que debe ser mayor que cero). La ventana de publicación y los días para "sin respuesta"
  son enteros mayores que cero; "sin respuesta" vale 21 si no se indica. La etiqueta del CV es solo
  texto: JobFinder no guarda el archivo.
- **PRF-003** — Editar crea una versión nueva solo si la definición cambió; guardar sin cambios no
  crea versión. Una versión guardada nunca se modifica.
- **PRF-004** — El nombre no puede repetirse entre los perfiles activos (sin distinguir mayúsculas
  ni espacios de los extremos).
- **PRF-005** — Un perfil no se elimina: se archiva. Archivado deja de usarse en búsquedas y conserva
  todas sus versiones. Desarchivar lo vuelve activo, salvo que su nombre choque con otro activo.
- **PRF-006** — Duplicar crea un perfil nuevo desde la versión actual del original, que empieza en
  la versión 1; el original no cambia.
- **PRF-007** — Las versiones anteriores se pueden consultar en orden, con su fecha y los campos que
  cambiaron respecto de la anterior; no se editan ni se restauran.
- **PRF-008** — La definición del perfil tiene un JSON Schema versionado (`schemaVersion`); toda
  definición guardada valida contra el esquema de su versión, y una definición que no valida se
  rechaza con el campo y el motivo.

### Criterios de aceptación
- [ ] Con el wizard se crea un perfil válido y aparece en la lista de activos.
- [ ] Un perfil sin nombre, sin palabras clave ni términos de título, o sin país, no se guarda y el
      wizard dice qué falta.
- [ ] Editar y guardar con cambios crea la versión 2; guardar sin cambios la deja en la 1.
- [ ] La lista de versiones muestra fecha y campos cambiados de cada una.
- [ ] Duplicar abre el wizard pre-llenado con la versión actual y crea un perfil nuevo en versión 1.
- [ ] Dos perfiles activos no pueden llamarse igual; un archivado sí puede compartir nombre con un
      activo, pero entonces no se desarchiva hasta renombrar uno de los dos.
- [ ] Archivar y desarchivar funcionan, y el archivado no aparece entre los activos.
- [ ] El wizard puede abrirse con un estado pre-llenado directo en el paso de resumen.
- [ ] El JSON Schema del perfil existe en el repo y lo sirve la API.

### Fuera de alcance
- Importar y exportar perfiles en JSON y el prompt para el agente: JF-014.
- Settings por fuente (lista de empresas de ATS): JF-008, con TD-004.
- Ejecutar búsquedas, elegibilidad y puntaje: JF-005.
- Restaurar una versión anterior.
- Eliminar perfiles.

### Dudas abiertas
<!-- Vacío. -->

---

## 2. Diseño

### Enfoque
Módulo `Profiles` en vertical slices (`docs/architecture.md` §4): `CreateProfile`, `UpdateProfile`,
`GetProfile`, `ListProfiles`, `ListProfileVersions`, `ArchiveProfile`, `UnarchiveProfile`, más
`GetProfileSchema`. La definición del perfil es un record C# (`ProfileDefinition`) que se guarda
entera como `jsonb` en cada versión. El JSON Schema se genera desde ese record y se versiona en
`agent/schemas/profile.v1.schema.json`; un test verifica que el archivo y el código no divergen
(ADR-008). Las reglas de PRF-002 que no expresa el esquema
(país, regiones y fuentes válidas) van en FluentValidation; PRF-004 en el handler, respaldada por
un índice único parcial. "Qué cambió" (PRF-007) se calcula al leer, comparando versiones
consecutivas campo por campo; no se guarda. Duplicar es solo del frontend: abre el wizard con la
versión actual y crea con `POST`. Las fuentes disponibles salen de `GET /api/sources`, que lista los
`SourceDescriptor` registrados (Modules depende de `Sources.Abstractions`, no de fuentes concretas).
En Angular: feature `profiles/` con un `ProfilesStore` (SignalStore), lista, detalle con versiones y
un wizard de pasos con formularios reactivos tipados — Básico (nombre, CV) · Búsqueda (palabras
clave, títulos, excluir, idiomas, ventana) · Ubicación y modalidad · Nivel y salario · Fuentes y
seguimiento · Resumen —, que acepta un estado inicial y un paso inicial.

### Superficie
| Método | Ruta | Propósito |
|---|---|---|
| GET | `/api/profiles?includeArchived=` | Lista con nombre, versión actual, estado |
| GET | `/api/profiles/{id}` | Perfil con su definición actual |
| POST | `/api/profiles` | Crear (versión 1) → 201 |
| PUT | `/api/profiles/{id}` | Editar: versión nueva solo si cambió (respuesta indica si se creó) |
| GET | `/api/profiles/{id}/versions` | Versiones con fecha y campos cambiados |
| POST | `/api/profiles/{id}/archive` | Archivar |
| POST | `/api/profiles/{id}/unarchive` | Desarchivar (409 si el nombre choca) |
| GET | `/api/profiles/schema` | JSON Schema de la definición (versión vigente) |
| GET | `/api/sources` | Fuentes disponibles: id, nombre, capacidades, atribución |

Errores como `ProblemDetails` con `type` estable: validación (400, con campo y motivo), nombre
repetido (409), no encontrado (404).

### Datos
Migración nueva, **no destructiva** (solo tablas nuevas):
- `search_profiles`: `id` (Guid v7), `name` (nombre actual, para el índice), `current_version`,
  `created_at`, `archived_at` (null = activo). Índice único parcial sobre `lower(trim(name))` donde
  `archived_at is null` (PRF-004).
- `search_profile_versions`: `profile_id`, `number` (PK compuesta), `schema_version`, `definition`
  (`jsonb`), `created_at`. Sin `UPDATE` desde el código (PRF-003).

`ProfileDefinition` (v1): `name`, `cvLabel?`, `keywords[]`, `titleTerms[]`, `excludedTerms[]`,
`languages[]`, `publishedWithinDays?`, `residenceCountry`, `acceptedRegions[]`, `workModes[]`,
`seniorities[]`, `minSalary? { amount, currency, period }`, `sources[]` (vacío = todas),
`staleAfterDays` (21). Listas vacías = no filtra.

### Plan de tests
| Regla / criterio | Test |
|---|---|
| PRF-001 | `PRF_001_profile_requires_name_keyword_or_title_term_and_residence_country` |
| PRF-002 | `PRF_002_closed_values_are_validated` · `PRF_002_min_salary_requires_positive_amount_and_currency` · `PRF_002_stale_after_days_defaults_to_21` |
| PRF-003 | `PRF_003_update_with_changes_creates_new_version` · `PRF_003_update_without_changes_keeps_version` · `PRF_003_previous_versions_are_unchanged` |
| PRF-004 | `PRF_004_active_profile_names_are_unique_ignoring_case_and_spaces` · `PRF_004_archived_profile_may_share_name` |
| PRF-005 | `PRF_005_archive_keeps_versions_and_hides_from_active` · `PRF_005_unarchive_fails_when_name_taken` |
| PRF-006 | `PRF_006_duplicate_prefills_current_version_and_creates_version_1` (Vitest, wizard + store) |
| PRF-007 | `PRF_007_versions_list_dates_and_changed_fields` |
| PRF-008 | `PRF_008_committed_schema_matches_definition` · `PRF_008_invalid_definition_is_rejected_with_field_and_reason` · `PRF_008_schema_endpoint_serves_current_schema` |
| Criterio: wizard pre-llenado en resumen | `PRF_008_wizard_opens_prefilled_on_summary` (Vitest) |
| Criterio: fuentes disponibles | `Sources_endpoint_lists_registered_descriptors` |
| Criterio: validación visible | `PRF_001_wizard_shows_missing_required_fields` (Vitest) |

Integración (Testcontainers) para endpoints, índice único y versiones; unit para validación y
cálculo de cambios; Vitest para store y wizard.

### Riesgos
- Esquema y versionado decididos en ADR-008: record como fuente de verdad con esquema generado,
  `schemaVersion` solo con cambios incompatibles, versiones como snapshots `jsonb` inmutables.
- El esquema será contrato de JF-014 (agente externo): cambiarlo después exige `v2` y validar
  perfiles guardados con su versión. Por eso PRF-008 nace ahora.
- `GET /api/sources` expone descriptores; si JF-008 cambia `SettingsType` (TD-004), este endpoint
  crecerá — fuera de alcance aquí.

---

## 3. Bitácora de construcción

### 2026-12-06 — Sesión 1: backend
- Hecho:
  - `Modules/Profiles/Definition/`: `ProfileDefinition` (record, fuente de verdad), normalización y
    diferencias (`ProfileDefinitions`), `ProfileSchema` (JSON Schema generado con `JsonSchemaExporter`:
    obligatorios, listas cerradas de `CountryCodes`/`Regions`/enums sin `Unknown`, patrones,
    `additionalProperties: false`, descripciones), `ProfileDefinitionValidator` (PRF-001, PRF-002) y
    límites compartidos (`ProfileLimits`).
  - `agent/schemas/profile.v1.schema.json` generado; se regenera con `SELROLE_UPDATE_SCHEMAS=1` al
    correr los tests.
  - `Persistence/Profiles/`: `SearchProfile` y `SearchProfileVersion` (snapshot `jsonb`); migración
    `AddSearchProfiles` (no destructiva) con índice único parcial `ux_search_profiles_active_name`.
    Aplicada a la base local el 2026-12-06 con confirmación del usuario
    (`dotnet ef database update --project src/JobFinder.Persistence`); los tests la aplican en
    Testcontainers.
  - Endpoints (`ProfileEndpoints`, `ProfilesModule`): listar, crear, ver, editar, versiones,
    archivar, desarchivar, `GET /api/profiles/schema` (fuera del OpenAPI: es un documento JSON
    Schema) y `GET /api/sources`. Errores `urn:selrole:problem:profile-invalid|profile-not-found|profile-name-taken`.
  - Host: `ProfileJson.Configure` en las opciones JSON (enums como texto sin números, números
    estrictos); `/health` sin cambios (sus tests siguen verdes).
  - Cliente Angular regenerado (`ProfilesService`, `SourcesService`, modelos).
  - Paquete solo de tests: `JsonSchema.Net` 9.7.0 (MIT) para comprobar que lo aceptado valida contra
    el esquema.
- Decisiones de implementación (dentro del diseño): las palabras clave conservan mayúsculas (`C#` ≠
  `c#` es un cambio); las listas de valores cerrados se ordenan al normalizar (reordenarlas no crea
  versión); editar un perfil archivado está permitido y la unicidad del nombre solo se exige si está
  activo; archivar es idempotente.
- Tests (RED visto antes de implementar en ambos bloques):
  - unit `ProfileDefinitionTests` (9) — pasan: `PRF_001_profile_requires_name_keyword_or_title_term_and_residence_country`,
    `PRF_002_closed_values_are_validated`, `PRF_002_min_salary_requires_positive_amount_and_currency`,
    `PRF_002_stale_after_days_defaults_to_21`, `PRF_008_committed_schema_matches_definition`,
    `PRF_008_accepted_definitions_validate_against_the_schema`, `PRF_008_schema_closes_the_vocabularies_from_code`,
    `PRF_008_invalid_definition_is_rejected_with_field_and_reason`, `PRF_003_normalization_makes_equivalent_definitions_equal`.
  - integración `ProfilesEndpointsTests` (12) — pasan: `PRF_003_update_with_changes_creates_new_version`,
    `PRF_003_update_without_changes_keeps_version`, `PRF_003_previous_versions_are_unchanged`,
    `PRF_004_active_profile_names_are_unique_ignoring_case_and_spaces`, `PRF_004_archived_profile_may_share_name`,
    `PRF_005_archive_keeps_versions_and_hides_from_active`, `PRF_005_unarchive_fails_when_name_taken`,
    `PRF_007_versions_list_dates_and_changed_fields`, `PRF_008_api_rejects_invalid_definition_with_problem_details`,
    `PRF_008_schema_endpoint_serves_current_schema`, `Profile_not_found_is_problem_details`,
    `Sources_endpoint_lists_registered_descriptors`.
  - Existentes de salud (3) — pasan.
- verify: `pwsh scripts/verify.ps1` → exit 0
- Falta / retomar en: **sesión 2, frontend** — `ProfilesStore`; rutas lista / detalle con versiones
  / nuevo / editar / duplicar (`?from=<id>`); wizard de 6 pasos con estado inicial y paso inicial;
  la tarjeta de salud pasa a una página de inicio y el encabezado suma navegación; tests Vitest
  `PRF_006_duplicate_prefills_current_version_and_creates_version_1`,
  `PRF_008_wizard_opens_prefilled_on_summary`, `PRF_001_wizard_shows_missing_required_fields`.

### 2026-12-06 — Sesión 2: frontend
- Hecho:
  - Alias en `tsconfig.json`: `@api/*` (cliente generado) y `@shared/*` (lo pedía la fila del
    backlog). Pendiente reflejarlo en `docs/architecture.md` §6 al cerrar (este skill solo escribe el
    documento de la feature).
  - Shell: la tarjeta de salud pasa a `home/home.page.ts` (sus tests se movieron sin cambios de
    comportamiento a `home.page.spec.ts`); el encabezado suma Inicio y Perfiles; rutas lazy con
    `withComponentInputBinding`.
  - `profiles/`: `profile-catalogs.ts` (249 países ISO con nombre en español vía `Intl.DisplayNames`,
    regiones, idiomas, modalidad, seniority, periodos y etiquetas de campos), `profile-form.ts`
    (formulario tipado por paso, conversión formulario ↔ `ProfileDefinition`, problemas por paso),
    `profiles.store.ts` (SignalStore sobre el cliente generado; errores de la API por campo y
    generales), `profile-wizard.ts/.html` (`mat-stepper` de 6 pasos, no lineal; acepta definición
    inicial y abrir en el resumen; valida antes de emitir `save`), `profile-view.ts` (definición en
    solo lectura), páginas de lista, detalle con historial y editor (nuevo / editar / duplicar con
    `?from=<id>`, que agrega " (copia)" al nombre).
- Decisiones de implementación: palabras clave, títulos y exclusiones se escriben separadas por coma;
  editar sin cambios navega al detalle igual (la API no crea versión); la lista de países del front
  duplica `CountryCodes` (si quedara atrás, la API rechaza con el campo y el motivo).
- Tests (Vitest, 21 en total, todos pasan):
  - test-first con RED visto: `PRF_008_wizard_opens_prefilled_on_summary`,
    `PRF_001_wizard_shows_missing_required_fields`, `saves the prefilled definition from the summary`,
    `shows the API field errors in the summary`, `opens on the first step by default`,
    `PRF_006_duplicate_prefills_current_version_and_creates_version_1`,
    `edits the current version with an update`, `starts a new profile empty`,
    `PRF_007_shows_versions_newest_first_with_changed_fields`, `PRF_005_lists_active_profiles_and_archives_one`.
  - escritos después del código (sin RED previo): `ProfilesStore` — `PRF_008_keeps_api_field_errors_for_the_wizard`,
    `PRF_005_reports_name_conflict_when_unarchiving`, `PRF_005_reloads_with_archived_when_asked`.
  - movidos sin cambios: los 3 de salud (`home.page.spec.ts`); `app.spec.ts` ahora prueba marca,
    enlace a Perfiles y botón de modo.
- verify: `pwsh scripts/verify.ps1` → exit 0
- Falta / retomar en: no se probó en un navegador real (solo jsdom); conviene una revisión visual
  del wizard en claro y oscuro antes de `/odd-verify JF-004`. → hecha, ver la entrada siguiente.

### 2026-12-06 — Revisión visual en navegador
- Hecho: API + `ng serve` en local, Chrome a 1280 px, recorrido de inicio, lista, detalle con
  versiones, wizard completo (crear un perfil a mano), editar y duplicar, en claro y oscuro. Se
  crearon tres perfiles "(prueba)" en la base local (con permiso del usuario). Capturas publicadas en
  un artefacto privado: https://claude.ai/artifact/5BCsQwncChqsLsJkeFpYpE
- Encontrado y corregido:
  - **Error:** el resumen del wizard dejaba de actualizarse al escribir (mostraba "Arq"). Causa:
    `toSignal(merge(valueChanges, statusChanges))` termina en `"INVALID"` igual que antes, y su
    `computed` interno no notifica. Ahora un contador (`scan`) sube con cada emisión. Test de
    regresión `updates the summary while the user types` (RED visto renderizando entre teclas).
  - Fechas en inglés: `LOCALE_ID` `es` con `registerLocaleData` en `app.config.ts`.
  - Stepper: etiquetas cortadas y el ícono de "editado" mostraba "cre" (la app no carga la fuente
    Material Icons): `labelPosition="bottom"`, etiquetas "Ubicación" y "Fuentes", íconos propios
    `matStepperIcon` con el número.
  - Contraste en oscuro: botones de texto y con borde usan `--selrole-primary` (`mat.button-overrides`)
    en lugar del relleno; el enlace activo usa `text-fg`.
  - Campos con relleno grises en oscuro: `surface-variant` → `--selrole-surface-muted`.
  - Pista de moneda partida: campo más ancho.
- Tests: 22 de Vitest — pasan.
- verify: `pwsh scripts/verify.ps1` → exit 0
- Falta / retomar en: `/odd-verify JF-004`. Al cerrar, reflejar en `docs/architecture.md` §6 los alias
  `@api/*` y `@shared/*`, el locale `es` y que la app no carga Material Icons (íconos propios).

### 2026-12-06 — Advertencias y sugerencias de `/odd-verify`
- Hecho (pedido por el usuario; ver la enmienda "Catálogo de vocabularios y esquema en el OpenAPI"):
  - Tests del store escritos sin RED: verificados por mutación (sin `fieldErrors` → falla
    `PRF_008_keeps_api_field_errors_for_the_wizard`; sin `detail` del 409 → falla
    `PRF_005_reports_name_conflict_when_unarchiving`; sin `includeArchived` → falla
    `PRF_005_reloads_with_archived_when_asked`). El código quedó intacto.
  - Copia de países en el frontend eliminada: `GET /api/profiles/catalog` (`ProfileCatalog`, de
    `CountryCodes` y `Regions`); el store lo carga una vez y el wizard arma países y regiones con él.
  - `GET /api/profiles/schema` entra al OpenAPI (`GetProfileSchema`); cliente regenerado.
  - Paleta: `scripts/theme-check.mjs` (`npm run theme:check`, nuevo paso `paleta (contraste)` en
    `verify`) comprueba 14 pares de texto en claro y oscuro y los 7 reemplazos de Material. Encontró
    que en claro el texto semántico no llegaba a AA (insignias 2,7–2,8:1, errores 3,8:1): nuevos
    tokens `--selrole-{success,warning,error,info}-ink` y los usos pasan a `text-*-ink`.
  - Tests de lo visual que jsdom sí ve: íconos del stepper sin ligaduras de fuente y locale `es`
    (ambos confirmados por mutación: sin `matStepperIcon` o sin `LOCALE_ID` fallan).
  - `docs/architecture.md` §6: tokens `*-ink` y `theme:check`, sin Material Icons, locale `es`, alias
    `@api/*` y `@shared/*`, vocabularios desde la API.
  - `docs/backlog.md`: TD-009 (prueba de humo end-to-end en navegador con Playwright).
  - Los tres perfiles "(prueba)" de la base local quedaron archivados (con sus 4 versiones).
- Lo que sigue sin test automático: etiquetas del stepper cortadas y ancho del campo de moneda (solo
  se ven en un navegador real) → TD-009.
- Tests: Vitest 26 — pasan; `Modules.Tests` + 2 (`PRF_002_catalog_serves_the_closed_vocabularies`,
  `PRF_008_schema_endpoint_is_in_openapi`) — pasan (RED visto antes de implementar ambos, y
  `PRF_002_wizard_offers_the_countries_and_regions_from_the_api`, `PRF_002_loads_the_catalog_from_the_api_once`).
- verify: `pwsh scripts/verify.ps1` → exit 0
- Falta / retomar en: `/odd-close JF-004`.

---

## 4. Enmiendas

### 2026-12-06 — Esquema y versionado decididos (sección 2: *Enfoque*, *Riesgos*)
ADR-008 decide lo que la sección 2 dejaba abierto: `ProfileDefinition` es la fuente de verdad y el
JSON Schema se genera desde él (con listas cerradas tomadas de `Regions`, `CountryCodes` y los
enums) y se compara contra `agent/schemas/profile.v1.schema.json`; `schemaVersion` sube solo con
cambios incompatibles, conservando los esquemas anteriores y convirtiendo en memoria; cada versión
del perfil es un snapshot `jsonb` inmutable. El plan de tests no cambia: `PRF_008_committed_schema_matches_definition`
cubre la comparación.

### 2026-12-06 — Catálogo de vocabularios y esquema en el OpenAPI (sección 2: *Superficie*, *Plan de tests*)
Lo pidió el usuario tras `/odd-verify`: el frontend tenía su propia copia de los 249 códigos de
país, y `GET /api/profiles/schema` estaba fuera del OpenAPI (JF-014 lo necesita en el cliente).
- Nuevo `GET /api/profiles/catalog`: países (`CountryCodes`) y regiones (`Regions`) que acepta la
  API; el wizard los toma de ahí y la copia del frontend se elimina. Test
  `PRF_002_catalog_serves_the_closed_vocabularies` (y el wizard recibe los países por input).
- `GET /api/profiles/schema` entra al OpenAPI como `GetProfileSchema`. Test
  `PRF_008_schema_endpoint_is_in_openapi`.
- Tests de lo visual que jsdom sí puede ver: contraste AA de la paleta en ambos temas, tokens de
  Material reemplazados, locale `es` y stepper sin texto de íconos de fuente.

---

## 5. Cierre
- **Implementado:**
  - Definición del perfil (`ProfileDefinition`) con normalización estable y JSON Schema generado
    desde el código, versionado en `agent/schemas/profile.v1.schema.json` (ADR-008).
  - Validación PRF-001/PRF-002 con mensajes en español por campo; vocabularios cerrados servidos por
    `GET /api/profiles/catalog`.
  - Perfiles versionados en `search_profiles` + `search_profile_versions` (snapshots `jsonb`
    inmutables, índice único parcial de nombres activos); migración `AddSearchProfiles`, no
    destructiva, aplicada a la base local.
  - API: listar (con archivados), crear, ver, editar (versión solo si cambió), versiones con campos
    cambiados, archivar, desarchivar, esquema (`GET /api/profiles/schema`, en el OpenAPI) y fuentes
    (`GET /api/sources`); errores como ProblemDetails con `type` estable.
  - Angular: navegación Inicio/Perfiles, lista, detalle con historial, wizard de 6 pasos con estado
    pre-llenado y apertura en el resumen, editor para nuevo/editar/duplicar.
  - Paleta: tokens `*-ink` para texto semántico, contraste AA en claro y oscuro comprobado por
    `npm run theme:check` (nuevo paso de `verify`); locale `es`; stepper sin fuente de íconos.
- **Verificado:** `pwsh scripts/verify.ps1` → exit 0 (2026-12-06, después de los últimos cambios),
  con tests de integración (Testcontainers) y el paso `paleta (contraste)`.
  - PRF-001 — `PRF_001_profile_requires_name_keyword_or_title_term_and_residence_country`,
    `PRF_001_wizard_shows_missing_required_fields` — pasan.
  - PRF-002 — `PRF_002_closed_values_are_validated`, `PRF_002_min_salary_requires_positive_amount_and_currency`,
    `PRF_002_stale_after_days_defaults_to_21`, `PRF_002_catalog_serves_the_closed_vocabularies`,
    `PRF_002_wizard_offers_the_countries_and_regions_from_the_api`, `PRF_002_loads_the_catalog_from_the_api_once` — pasan.
  - PRF-003 — `PRF_003_update_with_changes_creates_new_version`, `PRF_003_update_without_changes_keeps_version`,
    `PRF_003_previous_versions_are_unchanged`, `PRF_003_normalization_makes_equivalent_definitions_equal` — pasan.
  - PRF-004 — `PRF_004_active_profile_names_are_unique_ignoring_case_and_spaces`,
    `PRF_004_archived_profile_may_share_name` — pasan.
  - PRF-005 — `PRF_005_archive_keeps_versions_and_hides_from_active`, `PRF_005_unarchive_fails_when_name_taken`,
    `PRF_005_lists_active_profiles_and_archives_one`, `PRF_005_reports_name_conflict_when_unarchiving`,
    `PRF_005_reloads_with_archived_when_asked` — pasan.
  - PRF-006 — `PRF_006_duplicate_prefills_current_version_and_creates_version_1` — pasa.
  - PRF-007 — `PRF_007_versions_list_dates_and_changed_fields`, `PRF_007_shows_versions_newest_first_with_changed_fields` — pasan.
  - PRF-008 — `PRF_008_committed_schema_matches_definition`, `PRF_008_accepted_definitions_validate_against_the_schema`,
    `PRF_008_schema_closes_the_vocabularies_from_code`, `PRF_008_invalid_definition_is_rejected_with_field_and_reason`,
    `PRF_008_api_rejects_invalid_definition_with_problem_details`, `PRF_008_schema_endpoint_serves_current_schema`,
    `PRF_008_schema_endpoint_is_in_openapi`, `PRF_008_keeps_api_field_errors_for_the_wizard`,
    `PRF_008_wizard_opens_prefilled_on_summary` — pasan.
  - Criterios de aceptación: los 9 cubiertos por los tests anteriores; crear con el wizard y verlo en
    la lista también se recorrió a mano en Chrome (revisión visual, artefacto citado en la bitácora).
  - Tests que no partieron de un RED (store) verificados por mutación; los de stepper y locale, también.
- **Pendiente:**
  - TD-009 — prueba de humo end-to-end en navegador (Playwright): etiquetas cortadas del stepper y
    ancho del campo de moneda solo se ven en un navegador real.
  - JF-014 — perfil desde CV vía agente: consume el esquema (`GetProfileSchema` ya en el cliente) y
    el wizard pre-llenado que deja este ítem.
  - TD-004 — `SettingsType` sigue sin revisarse (pasa a JF-008, sin cambios aquí).
