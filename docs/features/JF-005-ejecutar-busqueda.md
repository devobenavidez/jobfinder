# JF-005 — Ejecutar búsqueda

- **Nivel:** Contrato — no se describe sin decidir (elegibilidad, puntaje, duplicados, "nuevas",
  caché), toca los términos de una fuente (Get on Board: caché < 24 h y retiro en 24 h, T&C §7.1)
  y cambia el contrato de fuentes (ADR-007: persistir el limitador, política de caché en el
  descriptor); varias sesiones en backend, persistencia y frontend.
- **Estado:** Cerrado
- **Fecha:** 2026-12-07
- **Módulos:** Jobs | Sources | Profiles | Web
- **ADRs:** ADR-007 (contrato de fuentes) · ADR-009 (política de caché en el descriptor y limitador persistente)

---

## 1. Qué se pidió

### Problema
Hay perfiles y fuentes, pero no se puede ver qué ofertas sirven: hay que consultar las fuentes con
un perfil y quedarse con las ofertas a las que se puede aplicar, ordenadas por qué tan bien encajan.

### Comportamiento esperado
- Desde un perfil activo, el usuario pulsa **"Buscar"**: corre con la **versión vigente** del perfil
  contra las fuentes del perfil (todas si no eligió ninguna). Mientras corre se muestra el progreso;
  al terminar se ven los resultados.
- Cada ejecución queda guardada con perfil, versión, fecha y estado de cada fuente.
- El resultado es la lista de ofertas **elegibles**, ordenada por puntaje, con la explicación del
  puntaje, la marca **"Nueva"** y, si aplica, **"Elegibilidad sin confirmar"**.
- **Cada oferta muestra todas las fuentes donde apareció, cada una con su nombre y su propio enlace**,
  y el usuario elige desde cuál aplicar ("así cumplimos con las políticas de ellos"). Si la misma
  oferta está en varias fuentes, salen los enlaces de cada una.
- Pantalla de resultados del perfil:
  1. Estado de cada fuente consultada: "consultada, N ofertas", "datos de hace X (limitada hasta
     Y)", "falló".
  2. Una tarjeta por oferta: título, empresa, modalidad, ubicación, puntaje con explicación
     desplegable, insignias, y un enlace por fuente ("Aplicar en Himalayas ↗").
  3. Orden por puntaje o por "primera vez vista"; filtro "solo nuevas".
  4. Ejecuciones anteriores: fecha, versión del perfil, total y nuevas; se puede abrir cualquiera y
     ver sus resultados como quedaron (salvo lo retirado de Get on Board).
- Si una fuente está limitada o caída, la búsqueda sigue con las demás y usa la última respuesta
  guardada de esa fuente, marcada con su antigüedad (acordado al cerrar JF-003).

### Reglas

- **JOB-001** — "Buscar" corre la versión vigente de un perfil activo contra las fuentes del perfil
  (todas si no eligió ninguna) y guarda la ejecución con perfil, versión, fecha y el estado de cada
  fuente: consultada, datos guardados de hace X (limitada hasta Y o falló) o falló sin datos.
- **JOB-002** — Una oferta es elegible si nombra el país de residencia, si incluye una región que
  contiene ese país (`CO` está en `LATAM` y en `AMERICAS`) o si es `WORLDWIDE`. Si nombra países o
  regiones y ninguno incluye al usuario, no es elegible y no se muestra.
- **JOB-003** — Las regiones aceptadas del perfil restringen: si hay alguna, la oferta es elegible
  solo si nombra el país de residencia, o incluye una región aceptada que contiene ese país, o es
  `WORLDWIDE` y `WORLDWIDE` está entre las aceptadas. Sin regiones aceptadas vale JOB-002.
- **JOB-004** — Una oferta que no dice países ni regiones se muestra marcada "Elegibilidad sin
  confirmar"; no se descarta.
- **JOB-005** — Si la oferta dice algo que choca con el perfil, se descarta; si no lo dice, se
  queda:
  - debe contener al menos una palabra clave o término de título (título o descripción); el filtro
    es local para todas las fuentes;
  - se descarta si contiene una palabra excluida (título o descripción);
  - se descarta si es más vieja que la ventana de publicación;
  - se descarta si su modalidad o su seniority no están entre las aceptadas;
  - se descarta por salario solo si su máximo es menor que el mínimo del perfil **en la misma
    moneda** (periodos convertidos a año: mes ×12, hora ×2080); en otra moneda no se compara.
  El idioma del perfil no filtra (la oferta no lo trae).
- **JOB-006** — Cada oferta tiene un puntaje de 0 a 100 que se explica factor por factor y es
  determinista (misma oferta, mismo perfil, mismo día → mismo puntaje):
  - términos de título en el título: hasta 30 (proporción);
  - palabras clave en el título: hasta 20; en la descripción: hasta 20 (proporción);
  - elegibilidad confirmada: 10; modalidad confirmada: 5; seniority confirmada: 5; salario en la
    moneda del perfil que llega al mínimo: 5;
  - recencia: 5 si es de hoy, bajando a 0 a los 14 días.
  Sin términos de título, sus 30 puntos se reparten en las palabras clave, y al revés. Las palabras
  se buscan como palabra completa, sin mayúsculas ni tildes (".NET" no coincide con "internet",
  "Java" no con "JavaScript"). Cada ejecución guarda el puntaje que calculó; no se recalcula hacia
  atrás.
- **JOB-007** — La misma oferta en varias fuentes se **agrupa, no se fusiona**: son la misma si
  tienen la misma URL para aplicar (sin parámetros de tracking, sin barra final, dominio sin
  mayúsculas) o la misma empresa y el mismo título normalizados (sin mayúsculas, tildes, puntuación
  ni sufijos como "Inc", "LLC", "S.A.S.", "Ltd") con fechas de publicación a no más de 14 días si
  ambas la dicen. No se comparan descripciones. Dentro de una fuente manda el `ExternalId` (SRC-008).
- **JOB-008** — Cada oferta muestra todas las fuentes donde apareció, cada una con su nombre y su
  propio enlace sin cambios (el que entrega el adaptador), y el usuario elige desde cuál aplicar.
  Cada fuente conserva sus datos (título, empresa, salario, ubicación) tal como los dio.
- **JOB-009** — Una oferta es "Nueva" si su grupo no apareció en ninguna ejecución anterior del
  mismo perfil (cualquier versión). Se guarda la fecha de primera vez vista por perfil. En la
  primera ejecución todo es nuevo; lo que desaparece y vuelve no es nuevo; lo que entra por un
  cambio del perfil sí.
- **JOB-010** — La última respuesta buena de cada fuente se guarda por consulta. Si tiene menos de
  la antigüedad que declara la fuente (Remotive 6 h; Jobicy, Himalayas y Get on Board 1 h) se usa
  sin llamar. Si la fuente está limitada o falla, se usa la última guardada, sin importar su
  antigüedad, marcada como "datos de hace X"; si no hay, la fuente queda sin datos y la búsqueda
  sigue con las demás.
- **JOB-011** — Get on Board: nunca se usa una respuesta suya de 24 h o más, y sus ofertas guardadas
  que no se confirmaron en las últimas 24 h se quitan de los resultados guardados (su enlace sale
  del grupo; si era la única fuente, sale la oferta). Las postulaciones las decide JF-006.
- **SRC-013** — El contador de límite y el bloqueo por `429` de cada fuente persisten: sobreviven a
  un reinicio de la API.
- **SRC-014** — Cada fuente declara en su descriptor cuánto tiempo se reusa una respuesta sin
  llamar y, si sus términos lo fijan, la antigüedad máxima con la que se puede usar o guardar
  (Get on Board: 24 h); coincide con `docs/sources.md`.

### Criterios de aceptación
- [ ] "Buscar" en un perfil activo guarda una ejecución con su versión y el estado de cada fuente;
      un perfil archivado no se puede buscar.
- [ ] Con la residencia `CO`: una oferta "solo US" no aparece, una `LATAM` sí, una sin ubicación
      aparece marcada "Elegibilidad sin confirmar".
- [ ] Con regiones aceptadas `LATAM`: una `WORLDWIDE` y una solo `AMERICAS` no aparecen; con
      `LATAM` y `WORLDWIDE`, la `WORLDWIDE` sí.
- [ ] Una oferta con palabra excluida, modalidad o seniority no aceptadas, o salario menor en la
      misma moneda no aparece; una que no dice esos datos sí.
- [ ] Cada oferta muestra su puntaje y su explicación, que suma el puntaje.
- [ ] La misma oferta en dos fuentes sale una vez con dos enlaces, cada uno con el nombre de su
      fuente.
- [ ] En la segunda ejecución solo lo no visto antes lleva "Nueva".
- [ ] Con una fuente limitada o caída, la búsqueda termina con las demás y usa la respuesta
      guardada con su antigüedad; Get on Board nunca con 24 h o más.
- [ ] Tras reiniciar la API, el límite de cada fuente sigue contado.
- [ ] Se ven las ejecuciones anteriores y se abre cualquiera.

### Fuera de alcance
- Filtrar o puntuar por idioma: `JobPosting` no trae el idioma y no se supone; el usuario lo ve en
  la oferta.
- Marcar ofertas cerradas de Jobicy (`/api/jobs/status`) y verificar si la URL sigue viva: JF-010.
- Ocultar ofertas y lista negra: JF-010. Marcar como postulada: JF-006. Análisis del agente: JF-007.
- Búsqueda programada y buscar con todos los perfiles a la vez: JF-009.
- Ver las ofertas descartadas con su motivo.
- Paginar las fuentes (TD-006), límites estimados (TD-007), clientes HTTP por fuente (TD-005).
- Comparar descripciones para detectar duplicados; convertir monedas.

### Dudas abiertas
<!-- Vacío. -->

---

## 2. Diseño

### Enfoque
Módulo nuevo `Modules/Jobs` en vertical slices (`RunSearch`, `ListRuns`, `GetRun`). `RunSearch`
toma la versión vigente del perfil, arma un `SourceQuery` por fuente y, por fuente, decide caché
fresco / llamada / caché de respaldo (JOB-010, JOB-011) usando solo `IJobSource` y su descriptor
(ADR-002: nada de fuentes concretas). Las fuentes se consultan en paralelo; una falla o límite de una
no corta a las demás. Las ofertas recibidas se guardan por `(source_id, external_id)` con la fecha de
última confirmación, se asignan a un grupo (JOB-007), pasan por elegibilidad (JOB-002…004), filtros
(JOB-005) y puntaje (JOB-006) — tres funciones puras sin base ni reloj propio, con tabla
país → regiones en `Jobs`. La ejecución guarda sus resultados (grupo, puntaje, explicación, marcas)
y la primera vez vista por perfil (JOB-009). El limitador (`SourceRateLimiter`) pasa a guardar su
estado por un puerto de almacenamiento que implementa `Persistence` (SRC-013). Un servicio en segundo
plano retira cada hora lo de Get on Board sin confirmar en 24 h (JOB-011), además de hacerlo al
inicio de cada ejecución. La ejecución es síncrona dentro del `POST` (4 fuentes con sus timeouts).
Frontend: botón "Buscar" en el detalle del perfil, página de resultados con `SearchRunsStore`.

### Superficie
| Método | Ruta | Propósito |
|---|---|---|
| POST | `/api/profiles/{id}/runs` | Ejecuta la búsqueda (JOB-001); 409 si el perfil está archivado |
| GET | `/api/profiles/{id}/runs` | Ejecuciones del perfil: fecha, versión, total, nuevas, estado de fuentes |
| GET | `/api/runs/{runId}` | Resultados de una ejecución: grupos con enlaces por fuente, puntaje y explicación, marcas |

Contrato de fuentes (ADR requerido):
- `SourceDescriptor` gana `CachePolicy Cache` con `FreshFor` (reuso sin llamar) y `MaxAge?` (límite
  de los términos, Get on Board 24 h). Toca los 4 adaptadores y la suite de contrato (SRC-014).
- Puerto `ISourceRateLimitStore` (cargar/guardar ventana y bloqueo por fuente), con implementación en
  memoria para los tests de fuentes y en Postgres en la API (SRC-013). Dónde vive el puerto
  (`Sources.Abstractions` o `Sources`) lo decide el ADR.

### Datos
Migración **no destructiva**, solo tablas nuevas:
- `source_rate_limits` (source_id PK, window_start, used, blocked_until).
- `source_responses` (source_id, query_hash, fetched_at, postings `jsonb`); se conserva la última
  buena por consulta.
- `job_postings` (id, source_id, external_id, único por fuente; datos de la oferta como llegaron;
  `jsonb` para `Extra`; first_seen_at, last_confirmed_at; group_id).
- `job_groups` (id, URL normalizada, clave empresa + título normalizados).
- `search_runs` (id, profile_id, profile_version, started_at, finished_at, estado de fuentes `jsonb`).
- `search_run_results` (run_id, group_id, score, explicación `jsonb`, eligibility_confirmed, is_new).
- `profile_seen_groups` (profile_id, group_id, first_seen_at).
El retiro de Get on Board borra filas de `job_postings` de esa fuente (datos de la fuente, no del
usuario); los resultados de ejecuciones anteriores pierden ese enlace.

### Plan de tests
| Regla / criterio | Test |
|---|---|
| JOB-001 | `JOB_001_run_uses_current_version_and_records_source_status` · `JOB_001_archived_profile_cannot_run` · `JOB_001_runs_only_profile_sources_or_all` · `JOB_001_search_button_runs_and_opens_results` (Web) |
| JOB-002 | `JOB_002_eligible_by_country_region_or_worldwide` · `JOB_002_named_places_without_user_are_not_eligible` |
| JOB-003 | `JOB_003_accepted_regions_restrict` · `JOB_003_worldwide_only_when_accepted` |
| JOB-004 | `JOB_004_unknown_location_is_kept_unconfirmed` · `JOB_004_shows_unconfirmed_badge` (Web) |
| JOB-005 | `JOB_005_requires_a_keyword_or_title_term` · `JOB_005_excluded_terms_discard` · `JOB_005_stated_mismatch_discards_unknown_keeps` · `JOB_005_salary_compares_same_currency_by_year` · `JOB_005_language_does_not_filter` |
| JOB-006 | `JOB_006_score_explains_every_point` · `JOB_006_whole_word_accent_insensitive_match` · `JOB_006_missing_title_terms_moves_weight_to_keywords` · `JOB_006_score_is_deterministic` · `JOB_006_shows_score_breakdown` (Web) |
| JOB-007 | `JOB_007_groups_by_normalized_apply_url` · `JOB_007_groups_by_company_and_title_within_14_days` · `JOB_007_different_titles_stay_separate` |
| JOB-008 | `JOB_008_group_keeps_each_source_posting_and_link` · `JOB_008_card_links_each_source_by_name` (Web) |
| JOB-009 | `JOB_009_new_only_when_group_unseen_for_profile` · `JOB_009_reappearing_posting_is_not_new` · `JOB_009_filters_only_new` (Web) |
| JOB-010 | `JOB_010_fresh_cache_skips_the_call` · `JOB_010_limited_or_failed_source_uses_saved_response_with_age` · `JOB_010_without_saved_response_source_has_no_data` · `JOB_010_shows_source_status` (Web) |
| JOB-011 | `JOB_011_getonbrd_response_older_than_24h_is_not_used` · `JOB_011_unconfirmed_getonbrd_postings_are_removed_after_24h` |
| SRC-013 | `SRC_013_rate_limit_survives_restart` · `SRC_013_block_from_429_survives_restart` |
| SRC-014 | `SRC_014_every_source_declares_cache_policy` (suite de contrato) · `SRC_014_cache_policy_matches_catalog` |
| Criterio: ejecuciones anteriores | `JOB_001_lists_previous_runs_and_opens_one` (API + Web) |

### Riesgos
- **ADR requerido → ADR-009** (escrito 2026-12-07): ampliar `SourceDescriptor` con la política de
  caché (contrato, toca los 4 adaptadores) y el puerto para persistir el limitador; cumplimiento de
  Get on Board (24 h). Revisión independiente en `/odd-verify`.
- Una ejecución síncrona puede tardar (timeouts de 4 fuentes en paralelo); si molesta, pasar a
  ejecución en segundo plano con estado (nueva decisión).
- El agrupamiento por empresa + título deja separadas variantes de título: error aceptado (mejor dos
  tarjetas que perder una).
- Remotive a 4/día: los tests de la ejecución usan fuentes falsas, nunca la red.
- Si el retiro de Get on Board falla en silencio se incumplen sus términos: test con reloj falso y
  log cuando no corre.

---

## 3. Bitácora de construcción

### 2026-12-07
- Hecho:
  - Contrato (ADR-009): `CachePolicy` obligatorio en `SourceDescriptor` y en los 4 adaptadores (Remotive
    6 h; Himalayas, Jobicy y Get on Board 1 h; Get on Board con `MaxAge` 24 h); tabla *Caché* en
    `docs/sources.md`.
  - Limitador persistente: `ISourceRateLimitStore` en `Sources.Abstractions`;
    `InMemorySourceRateLimitStore` por defecto; `DatabaseSourceRateLimitStore` en `Persistence`
    (`source_rate_limits`). `SourceRateLimiter` pasa a async: carga antes de la primera llamada y
    guarda cada cambio; si no puede, `SourceResponseException` y la llamada no sale.
  - Módulo `Jobs`:
    - `Matching/` con funciones puras: `Eligibility`, `RegionMembership`, `PostingFilter`, `Scoring`,
      `TextMatch` y `JobGrouping`;
    - `SearchRunner`: caché fresco / llamada / respaldo, upsert y agrupamiento, evaluación y nuevas;
    - `PostingRetirement` y `PostingRetirementService`, que retira al arrancar y cada hora;
    - `RunReads`, y los endpoints `POST/GET /api/profiles/{id}/runs` y `GET /api/runs/{runId}`.
  - Migraciones no destructivas: `AddSourceRateLimits` y `AddSearchRuns`, que solo crean tablas e
    índices. **No aplicadas a la base local**: esperan el visto bueno del usuario.
  - Web: `SearchRunsStore`, página `profiles/:id/runs/:runId` (estado por fuente, tarjetas con puntaje
    explicado, insignias, un enlace por fuente, orden, "solo nuevas", ejecuciones anteriores), botón
    "Buscar" y "Últimos resultados" en el detalle del perfil. Cliente regenerado.
- Tests:
  - SRC-014: `SRC_014_every_source_declares_cache_policy` (suite) y
    `SRC_014_cache_policy_matches_catalog` — pass.
  - SRC-013: `SRC_013_rate_limit_survives_restart`, `SRC_013_block_from_429_survives_restart`,
    `SRC_013_call_does_not_go_out_when_state_cannot_be_saved`,
    `SRC_013_sources_are_not_called_until_state_loads` y
    `SRC_013_api_keeps_rate_limit_state_in_the_database` (Postgres) — pass. Los SRC-010 existentes
    siguen en verde.
  - JOB-002…JOB-007 (unitarios): 41 tests en `tests/JobFinder.Modules.Tests/Jobs/{Eligibility,Filter,Scoring,Grouping}Tests.cs`
    — pass.
  - JOB-001 y JOB-008…JOB-011 (API con Postgres y fuentes falsas): 13 tests en
    `SearchRunsEndpointsTests.cs` — pass.
  - Web: `JOB_010_shows_source_status`, `JOB_008_card_links_each_source_by_name`,
    `JOB_006_shows_score_breakdown`, `JOB_004_shows_unconfirmed_badge`, `JOB_009_filters_only_new`,
    `JOB_009_sorts_by_first_seen`, `JOB_001_lists_previous_runs_and_opens_one`,
    `JOB_001_search_button_runs_and_opens_results` y
    `JOB_001_archived_profile_has_no_search_button` — pass.
  - RED visto en todos los tramos (compilación o aserción). Los de `SearchRunner`, que pasaron al
    primer intento tras el RED de compilación, se verificaron por mutación, y cada una rompió al
    menos un test:
    - sin caché fresco;
    - sin respaldo;
    - "nuevas" siempre;
    - sin agrupar;
    - todas las fuentes;
    - sin retiro al buscar;
    - sin retiro al arrancar.
- verify: `pwsh scripts/verify.ps1` → exit 0.
- Falta / retomar en:
  - aplicar las dos migraciones a la base local (con el visto bueno del usuario);
  - revisión visual de la página de resultados en el navegador (TD-009 sigue abierta);
  - luego `/odd-verify JF-005`, con la revisión independiente por ser Contrato.

### 2026-12-07 (revisión visual)
- Hecho:
  - migraciones `AddSourceRateLimits` y `AddSearchRuns` aplicadas a la base local, con el visto bueno
    del usuario;
  - perfil de prueba “.NET backend remoto” y una búsqueda real: 4 fuentes consultadas, una llamada
    a cada una, 79 ofertas, 26 resultados y una oferta agrupada de Himalayas y Remotive;
  - segunda búsqueda: las 4 fuentes “sin llamar” (caché fresca) y 0 nuevas.
- Hallazgos visuales, pendientes de decidir:
  - listas de países largas (Himalayas expande LATAM) que empujan las insignias;
  - códigos de región en inglés en la línea de lugar;
  - “Modalidad confirmada: Remote” en inglés;
  - el subtítulo del enlace secundario aparece por diferencias de mayúsculas;
  - JOB-005 deja pasar títulos genéricos (“developer”) sin .NET ni C#.
- Falta / retomar en: decidir los ajustes; luego `/odd-verify JF-005`.

### 2026-12-07 (correcciones de `/odd-verify`)
- Hecho:
  - el bloqueante (JOB-009 con el retiro de Get on Board), las 4 advertencias y las 4 sugerencias
    de la revisión independiente;
  - los 4 ajustes visuales.
  - Detalle en *Enmiendas*, entrada "Correcciones de la verificación independiente".
- Migración `AddPostingIdentitiesAndRunSnapshots`:
  - crea `posting_identities`, agrega `search_run_results.snapshot` (jsonb, `'{}'` por defecto) y
    copia los grupos existentes;
  - no borra ni transforma nada;
  - no está aplicada a la base local.
- Tests: los 11 nuevos de .NET fallaron primero y ahora pasan (94 en `Modules.Tests`).
  `JOB_001_unknown_profile_or_run_is_not_found` y `JOB_009_equal_scores_keep_a_stable_order`
  pasaron de entrada: los 404 ya estaban, y hoy el orden coincide por inserción. Web: 2 specs nuevos
  que también fallaron primero.
- verify: `pwsh scripts/verify.ps1` → exit 0.
- Falta / retomar en: aplicar la migración a la base local (con el visto bueno del usuario); luego
  `/odd-verify JF-005`.

### 2026-12-07 (correcciones de la segunda `/odd-verify`)
- Hecho: el bloqueante (ids de Get on Board en claro en `posting_identities`), la advertencia (el
  retiro de cada hora sin bloqueo) y 3 sugerencias. Ver *Enmiendas*.
- Migración `AddPostingIdentitiesAndRunSnapshots` rehecha: clave hash en lugar del id; no está
  aplicada a la base local.
- Tests: 98 en `Modules.Tests`. Los nuevos se probaron rompiendo el código: sin el bloqueo en el
  retiro, sin el plazo para fuentes desconocidas, sin el desempate y con la consulta ordenada, cada
  uno falla. El de la consulta no lo detectaba al principio, porque los datos ya venían en orden; se
  corrigieron los datos.
- Falta / retomar en: `/odd-verify JF-005`; aplicar la migración a la base local con el visto bueno
  del usuario.

### 2026-12-07 (correcciones de la tercera `/odd-verify`)
- Hecho: el piso de 24 h para fuentes desconocidas; la opción a para la explicación derivada de Get
  on Board; el test del retiro con señal; el SQL literal en la migración; el test de lectura de
  fuentes desconocidas. Ver *Enmiendas*.
- Tests: 101 en `Modules.Tests` y 8 en la página de resultados.
  - Probados rompiendo el código: sin el vaciado de explicaciones, el test falla.
  - `JOB_011_unknown_source_is_hidden_when_read` pasó de entrada: con Get on Board registrada, el
    plazo ya salía bien. El piso lo cubre `JOB_011_unknown_source_max_age_has_a_fixed_floor`, que
    falló primero.
- Falta / retomar en: `/odd-verify JF-005`; aplicar la migración a la base local con el visto bueno
  del usuario; anotar en ADR-009 lo de la clave seudónima (`/odd-adr`).

### 2026-12-07 (cuarta `/odd-verify` y ajuste final)
- Migración `AddPostingIdentitiesAndRunSnapshots` aplicada a la base local, con el visto bueno del
  usuario: las 79 ofertas guardadas tienen su identidad (clave y grupo coinciden). La versión vieja
  con ids en claro nunca se aplicó.
- Cuarta revisión independiente: sin bloqueantes. Se corrigió su advertencia (explicación de Get on
  Board vencida visible hasta la pasada de cada hora) con
  `JOB_011_detail_hides_explanation_of_expired_getonbrd_before_removal`, que falló primero.
- verify: `pwsh scripts/verify.ps1` → exit 0 (319 tests .NET, 38 web).
- Falta / retomar en: `/odd-close JF-005`; anotar en ADR-009 lo de la clave seudónima (`/odd-adr`).

---

## 4. Enmiendas

### 2026-12-07 — ADR-009 fija lo que el diseño dejaba abierto (sección 2)
- `ISourceRateLimitStore` vive en `Sources.Abstractions` y lo implementa `Persistence` (que pasa a
  referenciar `Sources.Abstractions`); el limitador escribe cada cambio antes de dejar salir la
  llamada.
- **Si no se puede guardar el estado del limitador, la llamada no sale** y la fuente cuenta como
  fallida; si no se pudo cargar al arrancar, no se llama a ninguna fuente hasta cargarlo. Test:
  `SRC_013_call_does_not_go_out_when_state_cannot_be_saved`.
- `CachePolicy(FreshFor, MaxAge)` es obligatorio en `SourceDescriptor`; la suite exige
  `FreshFor > 0` y `FreshFor ≤ MaxAge`.
- El retiro es genérico para toda fuente con `MaxAge` (JOB-011 se aplica a Get on Board por su
  descriptor, no por código propio) y corre también **al arrancar**, además de cada hora y al inicio
  de cada búsqueda. Test: `JOB_011_removal_runs_at_startup`.
- El caché guarda ofertas ya validadas, con clave id de fuente + hash del `SourceQuery` canónico.

### 2026-12-07 — Detalles de construcción que el diseño no fijaba (sección 2)
- **Sin tabla `job_groups`:** el grupo es el `group_id` de cada fila de `job_postings`; las claves
  de JOB-007 (URL normalizada, empresa + título) son columnas indexadas. Una oferta solo se agrupa
  con ofertas **de otras fuentes**, porque dentro de una fuente manda el `ExternalId`. Una oferta ya
  agrupada no cambia de grupo.
- **Estado por fuente:** `Queried` (consultada), `Cached` (no se llamó: respuesta reciente),
  `Limited` y `Failed`; las dos últimas llevan `DataFetchedAt` si se usó lo guardado. La pantalla
  muestra la antigüedad de esos datos respecto del inicio de la ejecución.
- **Grupo en el resultado:** puntaje = el de su mejor oferta; elegibilidad confirmada si alguna lo
  está; las ofertas del grupo van ordenadas por puntaje, y la primera encabeza la tarjeta.
- **Ventana de publicación en la consulta:** se lleva al inicio del día (UTC), para que el hash de
  la consulta, y con él el caché, no cambie entre búsquedas del mismo día.
- **`PostingLink.Seniority` va como texto:** un `Seniority?` volvía nulable el enum compartido en
  el OpenAPI, y con él las seniorities del perfil en el cliente generado.
- **Puntaje sin salario mínimo en el perfil:** el factor de salario vale 0 (la regla lo pide en la
  moneda del perfil).
- **Tests adicionales:**
  - `JOB_002_region_membership_uses_known_country_codes`;
  - `JOB_006_unconfirmed_and_unknown_add_nothing`;
  - `JOB_009_reappearing_posting_is_not_new`;
  - `JOB_009_sorts_by_first_seen`;
  - `JOB_001_archived_profile_has_no_search_button`.
- **El fixture de la API de búsquedas quita el servicio de retiro de cada hora:** con el reloj falso
  compartido corría entre tests y ocultaba si el retiro ocurre al buscar.
  `JOB_011_removal_runs_at_startup` crea su propia instancia.

### 2026-12-07 — Correcciones de la verificación independiente (sección 2)
- **Identidad que sobrevive al retiro (JOB-009):** tabla `posting_identities`
  `(source_id, external_id) → group_id`, sin contenido de la oferta. JOB-011 no la borra, así lo de
  Get on Board que se retira y vuelve cae en su grupo y no sale "Nueva". La migración copia el grupo
  de las ofertas ya guardadas.
- **Foto de cada ejecución (JOB-001, "como quedaron"):** `search_run_results.snapshot` guarda el
  enlace de cada oferta tal como quedó, **solo de fuentes sin `MaxAge`**. Lo de Get on Board no se
  guarda aparte: se lee vivo y nunca con 24 h o más sin confirmar (JOB-011), aunque el retiro de cada
  hora no haya corrido.
- **Totales de la lista = lo que se ve:** total y nuevas cuentan solo los resultados con algún
  enlace visible.
- **Una búsqueda a la vez:** `SearchRunGate` serializa las búsquedas del proceso; la segunda reusa
  la respuesta fresca de la primera y no gasta cupo.
- **Orden determinista:** empates de puntaje y fecha se desempatan por grupo; si varios grupos
  coinciden al agrupar, gana el de menor id.
- **Consulta canónica:** palabras clave y términos de título van sin repetir y en orden ordinal en
  la consulta y su hash; reordenarlos en el perfil no gasta otra llamada.
- **Registro del limitador:** `AddJobFinderPersistence` reemplaza el almacén en memoria, se registre
  antes o después de `AddJobSources`.
- **Textos:** factores de modalidad y seniority en español; regiones con su nombre en español; una
  lista de más de 6 países se corta en cinco y "y N países más"; el subtítulo del segundo enlace no
  aparece por diferencias de mayúsculas.
- **Tests nuevos:**
  - `JOB_009_retired_getonbrd_posting_that_returns_is_not_new`;
  - `JOB_009_equal_scores_keep_a_stable_order`;
  - `JOB_011_detail_hides_getonbrd_postings_unconfirmed_for_24h`;
  - `JOB_001_unknown_profile_or_run_is_not_found`;
  - `JOB_001_concurrent_runs_both_finish_and_share_the_call`;
  - `JOB_001_previous_run_shows_postings_as_they_were`;
  - `JOB_001_run_summary_counts_what_the_detail_shows`;
  - `JOB_006_factor_details_use_spanish_labels`;
  - `JOB_010_query_ignores_term_order`, `JOB_010_query_hash_changes_with_terms`;
  - `SRC_013_database_store_wins_regardless_of_registration_order`;
  - Web: `JOB_008_place_shows_regions_in_spanish_and_short_country_lists`,
    `JOB_008_alternate_link_subtitle_ignores_case`.

### 2026-12-07 — Segunda verificación independiente (sección 2)
- **Corrige la entrada anterior:** `posting_identities` no guardaba "sin contenido". El id de Get
  on Board es un slug con título, empresa y modalidad, y quedaba sin plazo (T&C §7.1, ADR-009).
  Ahora la tabla guarda solo `key` = sha256 de `fuente|id externo` y el grupo. La migración
  `AddPostingIdentitiesAndRunSnapshots` se rehízo antes de aplicarse en ninguna base y calcula la
  misma clave en SQL (`PostingIdentity.KeySql`).
- **El retiro de cada hora espera a la búsqueda en curso** (`SearchRunGate`): no borra entre la carga
  y el guardado.
- **Fuente que ya no está registrada:** su contenido se retira y se oculta con el plazo más estricto
  conocido (hoy 24 h): sin saber sus términos, se asume lo peor.
- **Consulta:** las fuentes reciben las palabras clave en el orden del usuario (sin repetir); solo la
  clave del caché las ordena.
- **Orden de resultados:** `ResultOrder.Sort` (puntaje, primera vez vista, grupo) con test unitario;
  sale `JOB_009_equal_scores_keep_a_stable_order`, que no detectaba si se quitaba el desempate.
- **Tests nuevos:**
  - `JOB_011_identities_keep_no_posting_content`;
  - `JOB_011_unknown_source_is_treated_as_the_strictest`;
  - `JOB_011_hourly_removal_waits_for_a_running_search`;
  - `JOB_009_equal_scores_order_by_group`, `JOB_009_equal_scores_newer_first_seen_goes_first`;
  - además, `JOB_011_detail_hides_getonbrd_postings_unconfirmed_for_24h` revisa también la lista.

### 2026-12-07 — Tercera verificación independiente (sección 2)
- **Piso fijo para fuentes desconocidas:** `SourceTerms.UnknownSourceMaxAge` = el `MaxAge` más corto
  entre las registradas y nunca más de 24 h, aunque ya no quede ninguna fuente con `MaxAge` (por
  ejemplo, si se quita el conector de Get on Board).
- **Explicación derivada de lo retirado (decisión del usuario, opción a):** la explicación del
  puntaje sale de la mejor oferta del grupo. Si esa oferta se retira y no quedó en la foto, el retiro
  vacía su explicación (`factors = []`). El número del puntaje se conserva, y la pantalla dice que
  la explicación se retiró por los términos de la fuente.
- **Clave de identidad:** es un sha256 de un id que se puede adivinar; seudonimiza, no anonimiza.
  Se acepta para una herramienta local y de un usuario: no guarda texto de la oferta, y sin el id
  no se recupera nada. Queda pendiente anotarlo en ADR-009 (`/odd-adr`).
- **Caché y recorte de Jobicy:** el caché ignora el orden de las palabras clave, pero Jobicy recorta
  su `tag` en 140 caracteres según ese orden. Al reordenarlas puede reusarse una respuesta pedida
  con otro recorte; es un compromiso aceptado. Dura lo que la frescura del caché (1 h), salvo que
  Jobicy esté limitada o falle: entonces se reusa su última respuesta guardada, de cualquier
  antigüedad (Jobicy no tiene `MaxAge`).
- **Migración:** el SQL de la clave va literal (migración congelada), igual a `PostingIdentity.KeySql`.
- **La explicación se oculta también al leer:** si la mejor oferta del grupo ya no se puede mostrar
  (Get on Board vencida antes de la pasada de cada hora), la explicación sale vacía, igual que después
  del retiro (cuarta verificación independiente).
- **Tests nuevos:**
  - `JOB_011_unknown_source_max_age_has_a_fixed_floor`;
  - `JOB_011_unknown_source_is_hidden_when_read`;
  - `JOB_011_removal_clears_explanations_taken_from_getonbrd`;
  - Web: `JOB_011_retired_explanation_says_why`;
  - `JOB_011_detail_hides_explanation_of_expired_getonbrd_before_removal`.
  - `JOB_011_hourly_removal_waits_for_a_running_search` ahora espera a que la búsqueda esté dentro
    de la fuente, con una señal en lugar de una demora.

---

## 5. Cierre
- **Implementado:**
  - Contrato de fuentes (ADR-009): `CachePolicy(FreshFor, MaxAge)` en cada descriptor, igual a la
    tabla "Caché" de `docs/sources.md`; limitador persistente por `ISourceRateLimitStore` en
    Postgres (`source_rate_limits`), que no deja salir una llamada si no puede guardar su estado.
  - Búsqueda (`Jobs`): elegibilidad por país y región (tabla país → regiones), filtros
    "lo que choca se descarta, lo desconocido se queda", puntaje explicable de 0 a 100 en español,
    agrupación entre fuentes con un enlace por fuente, "nuevas" por perfil, caché por consulta con
    respaldo marcado con su antigüedad, y una búsqueda a la vez.
  - Retiro por términos (JOB-011): al arrancar, cada hora y al buscar, para toda fuente con
    `MaxAge` y para fuentes que ya no están registradas (24 h como máximo). Lo vencido se oculta
    también al leer, y se vacía la explicación del puntaje que salió de una oferta retirada.
  - Identidad de oferta como sha256 de `fuente|id` (`posting_identities`): lo retirado que vuelve
    no sale "Nueva", y no se guarda contenido de Get on Board.
  - Foto de cada ejecución (`search_run_results.snapshot`) para fuentes sin `MaxAge`: las
    ejecuciones anteriores se ven como quedaron.
  - API: `POST`/`GET /api/profiles/{id}/runs` y `GET /api/runs/{runId}`, con ProblemDetails
    (`profile-archived`, `run-not-found`).
  - Web: botón "Buscar" y "Últimos resultados" en el perfil; página de resultados con el estado de
    cada fuente, tarjetas con puntaje explicado, insignias, enlace "Aplicar en <fuente> ↗" por
    fuente, orden, "Solo nuevas" y ejecuciones anteriores.
  - Migraciones `AddSourceRateLimits`, `AddSearchRuns` y `AddPostingIdentitiesAndRunSnapshots`;
    ninguna destructiva, las tres aplicadas a la base local.
  - Revisión visual con una búsqueda real (4 fuentes, una llamada a cada una) y cuatro pasadas de
    revisión independiente; sus correcciones están en *Enmiendas*.
- **Verificado:** `pwsh scripts/verify.ps1` → exit 0 (2026-12-07, después del último cambio: 319
  tests .NET, 38 web; el commit `0c05479` lleva ese mismo árbol). Todos los tests siguientes pasan:
  - JOB-001 — `JOB_001_run_uses_current_version_and_records_source_status`,
    `JOB_001_archived_profile_cannot_run`, `JOB_001_runs_only_profile_sources_or_all`,
    `JOB_001_lists_previous_runs_and_opens_one`, `JOB_001_unknown_profile_or_run_is_not_found`,
    `JOB_001_concurrent_runs_both_finish_and_share_the_call`,
    `JOB_001_previous_run_shows_postings_as_they_were`,
    `JOB_001_run_summary_counts_what_the_detail_shows`, `JOB_001_search_button_runs_and_opens_results`,
    `JOB_001_archived_profile_has_no_search_button`.
  - JOB-002 — `JOB_002_eligible_by_country_region_or_worldwide`,
    `JOB_002_named_places_without_user_are_not_eligible`, `JOB_002_region_membership_uses_known_country_codes`.
  - JOB-003 — `JOB_003_accepted_regions_restrict`, `JOB_003_worldwide_only_when_accepted`.
  - JOB-004 — `JOB_004_unknown_location_is_kept_unconfirmed`, `JOB_004_shows_unconfirmed_badge`.
  - JOB-005 — `JOB_005_requires_a_keyword_or_title_term`, `JOB_005_excluded_terms_discard`,
    `JOB_005_stated_mismatch_discards_unknown_keeps`, `JOB_005_salary_compares_same_currency_by_year`,
    `JOB_005_language_does_not_filter`.
  - JOB-006 — `JOB_006_score_explains_every_point`, `JOB_006_unconfirmed_and_unknown_add_nothing`,
    `JOB_006_whole_word_accent_insensitive_match`, `JOB_006_missing_title_terms_moves_weight_to_keywords`,
    `JOB_006_score_is_deterministic`, `JOB_006_factor_details_use_spanish_labels`,
    `JOB_006_shows_score_breakdown`.
  - JOB-007 — `JOB_007_groups_by_normalized_apply_url`,
    `JOB_007_groups_by_company_and_title_within_14_days`, `JOB_007_different_titles_stay_separate`.
  - JOB-008 — `JOB_008_group_keeps_each_source_posting_and_link`, `JOB_008_card_links_each_source_by_name`,
    `JOB_008_place_shows_regions_in_spanish_and_short_country_lists`,
    `JOB_008_alternate_link_subtitle_ignores_case`.
  - JOB-009 — `JOB_009_new_only_when_group_unseen_for_profile`, `JOB_009_reappearing_posting_is_not_new`,
    `JOB_009_retired_getonbrd_posting_that_returns_is_not_new`, `JOB_009_equal_scores_order_by_group`,
    `JOB_009_equal_scores_newer_first_seen_goes_first`, `JOB_009_filters_only_new`,
    `JOB_009_sorts_by_first_seen`.
  - JOB-010 — `JOB_010_fresh_cache_skips_the_call`,
    `JOB_010_limited_or_failed_source_uses_saved_response_with_age`,
    `JOB_010_without_saved_response_source_has_no_data`, `JOB_010_query_ignores_term_order`,
    `JOB_010_query_hash_changes_with_terms`, `JOB_010_shows_source_status`.
  - JOB-011 — `JOB_011_getonbrd_response_older_than_24h_is_not_used`,
    `JOB_011_unconfirmed_getonbrd_postings_are_removed_after_24h`, `JOB_011_removal_runs_at_startup`,
    `JOB_011_detail_hides_getonbrd_postings_unconfirmed_for_24h`,
    `JOB_011_detail_hides_explanation_of_expired_getonbrd_before_removal`,
    `JOB_011_removal_clears_explanations_taken_from_getonbrd`, `JOB_011_identities_keep_no_posting_content`,
    `JOB_011_hourly_removal_waits_for_a_running_search`, `JOB_011_unknown_source_is_treated_as_the_strictest`,
    `JOB_011_unknown_source_is_hidden_when_read`, `JOB_011_unknown_source_max_age_has_a_fixed_floor`,
    `JOB_011_retired_explanation_says_why`.
  - SRC-013 — `SRC_013_rate_limit_survives_restart`, `SRC_013_block_from_429_survives_restart`,
    `SRC_013_call_does_not_go_out_when_state_cannot_be_saved`,
    `SRC_013_sources_are_not_called_until_state_loads`, `SRC_013_api_keeps_rate_limit_state_in_the_database`,
    `SRC_013_database_store_wins_regardless_of_registration_order`.
  - SRC-014 — `SRC_014_every_source_declares_cache_policy`, `SRC_014_cache_policy_matches_catalog`.
  - Los 10 criterios de aceptación tienen test, y la búsqueda real de la revisión visual los mostró.
- **Pendiente:**
  - TD-010 — anotar en ADR-009 que la clave de identidad es seudónima (hash de un id que se puede
    adivinar) y por qué se acepta.
  - TD-011 — "Mientras corre se muestra el progreso": hoy solo el botón dice "Buscando…"; falta el
    progreso por fuente.
  - TD-012 — decidir si un término de título genérico ("developer") basta para pasar JOB-005: en la
    búsqueda real entraron ofertas sin .NET ni C# al final de la lista.
  - TD-009 sigue abierta (smoke test en navegador); esta revisión visual fue manual otra vez.
