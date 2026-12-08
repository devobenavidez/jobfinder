# JF-010 — Ocultar ofertas, bloquear empresas y detectar ofertas cerradas

- **Nivel:** Contrato — no se entendía sin investigar (cómo saber que una oferta cerró, por fuente);
  toca los términos de las fuentes (Jobicy: una pasada por hora; nada de pedir páginas de oferta) y
  el contrato `Sources.Abstractions` (`JobPosting.ExpiresAt`, consulta de estado); convive con las
  postulaciones; varias sesiones.
- **Estado:** Cerrado
- **Fecha:** 2026-12-07
- **Módulos:** Jobs | Sources | Applications | Web
- **ADRs:** ADR-011

---

## 1. Qué se pidió

Respuestas del usuario en `/odd-start` (2026-12-07). Absorbe **TD-012**.

### Problema
Al usar Selrole a diario vuelven a aparecer ofertas que no interesan, de empresas que no interesan
y ofertas que ya cerraron. Además, un término de título genérico ("Senior") deja pasar ofertas que no
tienen ninguna palabra clave del perfil.

### Comportamiento esperado
- Desde los resultados, el usuario **oculta** una oferta (con todas sus fuentes) con un motivo
  opcional, o **bloquea su empresa**. Dejan de aparecer en las búsquedas siguientes de todos sus
  perfiles.
- Una página lista lo oculto y las empresas bloqueadas; desde ahí se desoculta o desbloquea.
- Las ofertas que su fuente da por cerradas dejan de aparecer. Una postulación cuya oferta cerró lo
  muestra, sin cambiar nada más.
- Con palabras clave en el perfil, una oferta sin ninguna de ellas ya no entra por un término de
  título.

### Reglas
- **JOB-012** — Bloquear una empresa la saca de todas las búsquedas siguientes, en todos los
  perfiles. La lista es global y compara el nombre normalizado como JOB-007 (sin mayúsculas, tildes
  ni sufijos societarios). Al bloquear, si la empresa tiene postulaciones, se avisa cuántas y que no
  les pasa nada. Desbloquear la vuelve a mostrar desde la siguiente búsqueda.
- **JOB-013** — Ocultar una oferta saca su grupo (todas sus fuentes) de las búsquedas siguientes de
  todos los perfiles, con un motivo opcional. Una oferta con postulación no se puede ocultar.
  Desocultar la vuelve a mostrar desde la siguiente búsqueda.
- **JOB-014** — Lo oculto y lo bloqueado se ven en una lista, con fecha y motivo, desde la que se
  deshace. Las ejecuciones anteriores se abren como quedaron (JOB-001), con la marca "Oculta",
  "Empresa bloqueada" o "Cerrada" en lo que hoy lo está. Una oferta oculta, bloqueada o cerrada no
  cuenta en el total ni como "nueva" de las búsquedas siguientes.
- **JOB-015** — *Supersedes: JOB-005.* Lo que choca con el perfil se descarta; lo que la oferta no
  dice, se queda. Si el perfil tiene palabras clave, la oferta debe contener **al menos una** (título
  o descripción); los términos de título solo suman puntaje. Si el perfil no tiene palabras clave,
  debe contener al menos un término de título. Se descarta si contiene una palabra excluida, si es más
  vieja que la ventana de publicación, si su modalidad o seniority no están entre las aceptadas, o si
  su salario máximo es menor que el mínimo del perfil en la misma moneda (mes ×12, hora ×2080). El
  idioma no filtra. (De TD-012.)
- **JOB-016** — Una oferta está cerrada si (a) su fecha de vencimiento ya pasó, (b) su fuente la
  confirma cerrada al consultar su estado, o (c) es de Remotive y no viene en una respuesta nueva que
  trae la categoría completa. Desaparecer del feed de cualquier otra fuente **no** la cierra, y
  "estado desconocido" tampoco. Una oferta cerrada no aparece en las búsquedas siguientes. Nunca se
  pide la página de una oferta para saberlo.
- **SRC-015** — Una fuente entrega la fecha de vencimiento de una oferta solo si su API la da
  (Himalayas y Jobicy: `expiryDate`); si no, queda vacía (SRC-001).
- **SRC-016** — Una fuente puede ofrecer la consulta de estado de ofertas ya vistas (Jobicy:
  `/api/jobs/status`). Responde abierta, cerrada o desconocida por oferta, y respeta los términos de
  la fuente: Jobicy en lotes de hasta 100, una pasada por hora como máximo y nunca en el minuto 00.
- **APP-009** — Si la oferta desde la que se postuló cierra (JOB-016), la postulación lo muestra
  ("La oferta cerró en <fuente> el <fecha>") en la lista y el detalle. Es solo un aviso: nunca cambia
  el estado, ni archiva, ni reinicia el reloj de "Sin respuesta".

### Criterios de aceptación
- [ ] Desde los resultados se puede ocultar una oferta (motivo opcional) y bloquear su empresa; la
      siguiente búsqueda no las muestra, en ningún perfil.
- [ ] Una oferta con postulación no tiene el botón "Ocultar".
- [ ] Bloquear una empresa con postulaciones avisa cuántas son; las postulaciones no cambian.
- [ ] La página de ocultas y bloqueadas permite deshacer; lo deshecho vuelve en la siguiente
      búsqueda.
- [ ] Al reabrir una ejecución anterior, lo oculto, bloqueado o cerrado aparece con su marca.
- [ ] Con palabras clave en el perfil, una oferta "Senior …" sin ninguna palabra clave no aparece.
- [ ] Una oferta de Himalayas o Jobicy con vencimiento pasado no aparece.
- [ ] Una oferta de Jobicy que su `/api/jobs/status` da por cerrada no aparece; "unknown" no la cierra.
- [ ] La consulta de estado de Jobicy corre como máximo una vez por hora, en lotes de ≤ 100 y nunca
      en el minuto 00; los tests no llaman a la red.
- [ ] Una postulación cuya oferta cerró muestra el aviso y conserva estado, archivo y reloj.

### Fuera de alcance
- Pedir la página de una oferta o su enlace de aplicar para ver si sigue viva (scraping).
- Bloquear fuentes enteras desde la lista negra (el perfil ya elige fuentes).
- Ocultar solo para un perfil, u ocultar también en ejecuciones anteriores.
- Archivar o cambiar postulaciones al bloquear o al cerrar una oferta.
- Paginación de fuentes (TD-006, con JF-008) y progreso de la búsqueda (TD-011).

### Dudas abiertas

---

## 2. Diseño

### Enfoque
Dos tablas globales nuevas en Jobs (`blocked_companies`, `hidden_groups`) que `SearchRunner` aplica
como filtros después del agrupamiento (JOB-007), igual que JOB-011. El contrato de fuentes crece en
dos puntos opcionales (**ADR**): `JobPosting.ExpiresAt` y una capacidad de consulta de estado que la
clase base implementa por HTTP, como el resto de las llamadas (SRC-010), declarada en el
`SourceDescriptor` y con su propio límite. El cierre se guarda en `StoredPosting` (`ClosedAt`,
`ClosedBy`: vencimiento / fuente / ausencia). El servicio horario de retiro (`PostingRetirement`)
suma la pasada de estado de Jobicy: ofertas suyas no cerradas, vistas en los últimos 30 días o
con postulación, en lotes de 100, fuera del minuto 00. La ausencia en Remotive se marca al guardar
una respuesta nueva solo si `job-count == total-job-count`. JOB-015 cambia una condición del filtro
de `Matching` y sus tests de JOB-005 pasan a JOB-015.

### Superficie
| Método | Ruta | Propósito |
|---|---|---|
| GET | `/api/blocked-companies` | Empresas bloqueadas, con fecha y nº de postulaciones |
| POST | `/api/blocked-companies` | Bloquear `{ company }`; responde el aviso de postulaciones (JOB-012) |
| DELETE | `/api/blocked-companies/{id}` | Desbloquear |
| GET | `/api/hidden-groups` | Ofertas ocultas: título, empresa, fuentes, motivo, fecha |
| POST | `/api/hidden-groups` | Ocultar `{ groupId, reason? }`; 409 si el grupo tiene postulación (JOB-013) |
| DELETE | `/api/hidden-groups/{groupId}` | Desocultar |
| GET | `/api/runs/{runId}` | (cambia) cada resultado lleva `Hidden`, `CompanyBlocked`, `Closed` para las marcas de JOB-014 |
| GET | `/api/applications…` | (cambia) `ClosedNotice { SourceName, ClosedAt }?` (APP-009) |

Web: botones "Ocultar" y "Bloquear empresa" en cada tarjeta de resultados (confirmación en línea,
motivo opcional); página `/hidden` "Ocultas y bloqueadas" (enlazada desde resultados y perfiles);
marcas en ejecuciones anteriores; aviso en lista y detalle de postulaciones.

### Datos
- `blocked_companies (id, company_key único, company_name, created_at)`.
- `hidden_groups (group_id PK, reason, created_at)` — sin FK a `job_postings` (el grupo puede
  retirarse por JOB-011).
- `job_postings`: + `expires_at`, `closed_at`, `closed_by` (nullable).
- Migración **aditiva**, no destructiva. Las postulaciones no cambian de esquema: el aviso se calcula
  al leer desde la oferta de origen.
- Contrato: `JobPosting` + `ExpiresAt` (opcional, por defecto null); capacidad de estado en
  `Sources.Abstractions` (forma exacta en el ADR). Las fuentes sin `expiryDate` no cambian.

### Plan de tests
| Regla / criterio | Test |
|---|---|
| JOB-012 | `JOB_012_blocked_company_is_left_out_of_every_profile` · `JOB_012_company_match_is_normalized` · `JOB_012_block_reports_applications_and_keeps_them` · `JOB_012_unblock_shows_it_again` · `JOB_012_card_blocks_company` (Web) |
| JOB-013 | `JOB_013_hidden_group_is_left_out_of_later_runs` · `JOB_013_group_with_application_cannot_be_hidden` · `JOB_013_unhide_shows_it_again` · `JOB_013_card_hides_with_optional_reason` (Web) · `JOB_013_applied_card_has_no_hide_button` (Web) |
| JOB-014 | `JOB_014_previous_run_marks_hidden_blocked_and_closed` · `JOB_014_hidden_and_closed_do_not_count_as_new` · `JOB_014_list_page_undoes` (Web) · `JOB_014_previous_run_shows_marks` (Web) |
| JOB-015 | `JOB_015_with_keywords_a_title_term_alone_is_not_enough` · `JOB_015_without_keywords_a_title_term_is_required` · `JOB_015_title_terms_still_add_score` · tests de JOB-005 renombrados a JOB-015 |
| JOB-016 | `JOB_016_expired_posting_is_left_out` · `JOB_016_source_closed_posting_is_left_out` · `JOB_016_unknown_status_does_not_close` · `JOB_016_missing_from_complete_remotive_response_closes` · `JOB_016_missing_from_partial_or_other_feeds_does_not_close` · `JOB_016_status_pass_runs_hourly_in_batches_off_minute_zero` |
| SRC-015 | `SRC_015_himalayas_maps_expiry_date` · `SRC_015_jobicy_maps_expiry_date` · `SRC_015_sources_without_expiry_leave_it_empty` (suite de contrato) |
| SRC-016 | `SRC_016_jobicy_status_maps_active_closed_unknown` (fixture real) · `SRC_016_status_batches_at_most_100` · `SRC_016_status_respects_rate_limit` |
| APP-009 | `APP_009_closed_posting_shows_notice_and_changes_nothing` · `APP_009_shows_closed_notice` (Web) |

### Riesgos
- **ADR requerido:** cambia `Sources.Abstractions` (`JobPosting.ExpiresAt` y la capacidad de
  consulta de estado) y decide qué cuenta como "cerrada" por fuente (incluida la inferencia por
  ausencia en Remotive, que Remotive no documenta: se apoya en que la respuesta trae la categoría
  completa y se comprueba con la respuesta real guardada).
- Términos: Jobicy pide una pasada de estado por hora como máximo, fuera del minuto 00; el fixture de
  `/api/jobs/status` se graba con **una** llamada.
- JOB-015 cambia lo que ven los perfiles actuales: un perfil con palabras clave verá menos ofertas.
- Una oferta con postulación queda fuera de "ocultar", pero puede quedar fuera por empresa bloqueada
  o por cerrada: la postulación sigue intacta en Postulaciones (APP-009, invariante de CLAUDE.md).

---

## 3. Bitácora de construcción

### 2026-12-07
- Hecho:
  - **Contrato (ADR-011):** `JobPosting.ExpiresAt`, `IJobStatusSource` + `PostingStatus`,
    `StatusCheckPolicy` y `SourceDescriptor.ListingIsComplete`. La clase base valida el vencimiento
    (anterior a la publicación → vacío) y hace la consulta de estado con su límite propio
    (`<id>/status`) y la misma traducción de fallas.
  - **Fuentes:** Himalayas y Jobicy pasan `expiryDate` a `ExpiresAt` (sale de `Extra`); Jobicy
    implementa `/api/jobs/status` (lotes de 100, 10 lotes/hora, `AvoidMinuteZero`); Remotive declara
    `ListingIsComplete` y rechaza una respuesta con `job-count` ≠ `total-job-count`. Fixture real
    `Fixtures/jobicy/status-ok.json` grabado con **una** llamada (5 `active`, 1 `unknown`; el caso
    `closed` se prueba con una respuesta armada con la forma de la spec). `docs/sources.md` gana la
    sección "Ofertas cerradas" y un test la compara con el código.
  - **Búsqueda:** JOB-015 en `PostingFilter`; tablas `blocked_companies`, `hidden_groups` y
    `source_status_passes` (última pasada de estado por fuente, para no pasar de una por hora aunque
    la API se reinicie; no estaba en *Datos*, es aditiva) y columnas `expires_at`, `closed_at`,
    `closed_by` en `job_postings` (migración `AddHiddenBlockedClosed`, solo agrega). `SearchRunner`
    marca vencidas y ausentes, reabre por el mismo camino, y deja fuera lo oculto, bloqueado y
    cerrado. `PostingStatusCheck` + `PostingStatusCheckService` (revisa cada 5 min; decide una
    pasada por hora fuera del minuto 00; espera a la búsqueda en curso). Endpoints de bloqueadas y
    ocultas; marcas `Hidden`/`CompanyBlocked`/`Closed` en `RunResultItem`.
  - **Postulaciones:** `ApplicationSummary.Closed` (`ClosedNotice`), calculado al leer.
  - **Web:** botones "Ocultar" y "Bloquear empresa" con confirmación en la tarjeta (motivo opcional,
    aviso de postulaciones al bloquear), marcas "Oculta", "Empresa bloqueada" y "Cerrada", página
    `/hidden` "Ocultas y bloqueadas", aviso de oferta cerrada en lista y detalle de postulaciones.
    La marca gris pasó a texto principal: con texto secundario daba 4,34:1 (`theme-check` suma el par).
- Tests (todos pasan):
  - Fuentes: `SRC_015_expiry_before_publication_is_dropped` · `SRC_015_consistent_expiry_is_kept` ·
    `SRC_015_expiry_is_never_before_publication` (suite) · `SRC_015_himalayas_maps_expiry_date` ·
    `SRC_015_jobicy_maps_expiry_date` · `SRC_015_getonbrd_without_expiry_leaves_it_empty` ·
    `SRC_015_remotive_without_expiry_leaves_it_empty` · `SRC_016_status_policy_matches_the_capability`
    (suite) · `SRC_016_jobicy_status_maps_active_closed_unknown` · `SRC_016_jobicy_closed_and_missing_ids` ·
    `SRC_016_status_batches_at_most_100` · `SRC_016_status_has_its_own_rate_limit` ·
    `SRC_016_status_failures_are_typed` · `SRC_016_closure_capabilities_match_catalog` ·
    `JOB_016_remotive_declares_a_complete_listing` · `JOB_016_listing_complete_source_rejects_partial_response`.
  - Búsqueda: `JOB_015_with_keywords_a_title_term_alone_is_not_enough` ·
    `JOB_015_without_keywords_a_title_term_is_required` · `JOB_015_title_terms_still_add_score` ·
    los de JOB-005 renombrados a `JOB_015_*` · 18 de `HideBlockCloseTests` (JOB-012 ×5, JOB-013 ×4,
    JOB-014 ×2, JOB-016 ×7).
  - Postulaciones: `APP_009_closed_posting_shows_notice_and_changes_nothing`.
  - Web: `JOB_013_card_hides_with_optional_reason` · `JOB_013_hide_without_reason_sends_null` ·
    `JOB_013_applied_card_has_no_hide_button` · `JOB_012_card_blocks_company` ·
    `JOB_014_previous_run_shows_marks` · `JOB_014_list_page_undoes` · `APP_009_shows_closed_notice` ·
    `APP_009_open_posting_has_no_notice`.
  - Los de búsqueda y web se escribieron junto con el código: en vez de verlos en rojo primero, se
    mutaron 10 comportamientos del backend y 5 de la web (y el catálogo) y su test falló en todos.
- verify: `pwsh scripts/verify.ps1` → exit 0 (395 tests .NET con integración, 57 web).
- Falta / retomar en: aplicar la migración `AddHiddenBlockedClosed` a la base local (mostrarla
  antes), revisión visual en el navegador y `/odd-verify JF-010`.

---

## 4. Enmiendas

### 2026-12-07 — ADR-011 fija la forma del contrato y de la pasada de estado (secciones: 2)
- `JobPosting.ExpiresAt` es el último parámetro opcional del record; la clase base lo vacía si es
  anterior a `PublishedAt`.
- `IJobStatusSource` + `StatusCheckPolicy(BatchSize, RateLimit, AvoidMinuteZero)` con límite propio
  `<id>/status`; `SourceDescriptor.ListingIsComplete` para el cierre por ausencia (Remotive lanza
  `SourceResponseException` si `job-count` ≠ `total-job-count`).
- El cierre es reversible: si la fuente vuelve a entregarla abierta, se reabre.
- Tests que se suman al plan: `SRC_015_expiry_before_publication_is_dropped`,
  `SRC_016_status_has_its_own_rate_limit`, `JOB_016_listing_complete_source_rejects_partial_response`,
  `JOB_016_closed_posting_reopens_when_the_source_returns_it_open`.

---

## 5. Cierre (2026-12-08)

### Implementado
- **Contrato (ADR-011):** `JobPosting.ExpiresAt` opcional al final; `IJobStatusSource`,
  `PostingStatus`, `StatusCheckPolicy(BatchSize, RateLimit, AvoidMinuteZero)` con clave de rate
  limit `<id>/status`; `SourceDescriptor.ListingIsComplete`; validación en `JobPostingValidator`
  que vacía un vencimiento anterior a la publicación.
- **Fuentes:** Himalayas y Jobicy mapean `expiryDate` a `ExpiresAt`; Jobicy implementa
  `IJobStatusSource` sobre `/api/jobs/status` (100 por lote, 10 lotes/hora, fuera del minuto 00);
  Remotive declara `ListingIsComplete: true` y lanza `SourceResponseException` si
  `job-count ≠ total-job-count`. Fixture real `jobicy/status-ok.json` grabado con una llamada.
- **Búsqueda:** JOB-015 en `PostingFilter` (palabra clave obligatoria si el perfil las tiene,
  título solo suma puntaje). Tablas `blocked_companies`, `hidden_groups`, `source_status_passes`
  y columnas `expires_at`, `closed_at`, `closed_by` en `job_postings` (migración
  `20261207233720_AddHiddenBlockedClosed`, aditiva). `SearchRunner` cierra por vencimiento y por
  ausencia (listados completos) antes de guardar; reabre por el mismo camino que cerró; excluye lo
  oculto, bloqueado y cerrado. `PostingStatusCheck` + `PostingStatusCheckService` revisa cada
  5 min y decide una pasada por hora por fuente. Endpoints `/api/blocked-companies` y
  `/api/hidden-groups` con sus 404/409 y la idempotencia del bloqueo. `RunResultItem` lleva las
  marcas `Hidden`, `CompanyBlocked`, `Closed`.
- **Postulaciones:** `ApplicationSummary.Closed` (`ClosedNotice { SourceName, ClosedAt }`),
  calculado al leer. Nada toca `Applications`.
- **Web:** botones "Ocultar" y "Bloquear empresa" en cada tarjeta, con motivo opcional, aviso de
  postulaciones y confirmación en línea; marcas "Oculta", "Empresa bloqueada" y "Cerrada" en
  ejecuciones anteriores; página `/hidden` "Ocultas y bloqueadas"; aviso de oferta cerrada en lista
  y detalle de postulaciones. `theme-check` suma el par texto principal / `surface-muted`.

### Verificado
- `pwsh scripts/verify.ps1` → exit 0 (395 tests .NET con integración, 57 tests web).
- JOB-012: `JOB_012_blocked_company_is_left_out_of_every_profile`, `_company_match_is_normalized`,
  `_block_reports_applications_and_keeps_them`, `_unblock_shows_it_again`,
  `_blocking_twice_is_one_entry_and_name_is_required`, `_card_blocks_company` (Web).
- JOB-013: `JOB_013_hidden_group_is_left_out_of_later_runs`,
  `_group_with_application_cannot_be_hidden`, `_unhide_shows_it_again`, `_unknown_group_is_not_found`,
  `_card_hides_with_optional_reason` (Web), `_hide_without_reason_sends_null` (Web),
  `_applied_card_has_no_hide_button` (Web).
- JOB-014: `JOB_014_previous_run_marks_hidden_blocked_and_closed`,
  `_hidden_and_closed_do_not_count_as_new`, `_list_page_undoes` (Web), `_previous_run_shows_marks` (Web).
- JOB-015: `JOB_015_with_keywords_a_title_term_alone_is_not_enough`,
  `_without_keywords_a_title_term_is_required`, `_title_terms_still_add_score`,
  `_excluded_terms_discard`, `_stated_mismatch_discards_unknown_keeps`,
  `_salary_compares_same_currency_by_year`, `_language_does_not_filter` (supersede JOB-005).
- JOB-016: `JOB_016_expired_posting_is_left_out`, `_source_closed_posting_is_left_out`,
  `_unknown_status_does_not_close`, `_status_pass_runs_hourly_in_batches_off_minute_zero`,
  `_missing_from_complete_remotive_response_closes`,
  `_missing_from_partial_or_other_feeds_does_not_close`,
  `_closed_posting_reopens_when_the_source_returns_it_open`,
  `_remotive_declares_a_complete_listing`, `_listing_complete_source_rejects_partial_response`.
- SRC-015: `SRC_015_himalayas_maps_expiry_date`, `_jobicy_maps_expiry_date`,
  `_getonbrd_without_expiry_leaves_it_empty`, `_remotive_without_expiry_leaves_it_empty`,
  `_expiry_is_never_before_publication` *(suite)*, `_expiry_before_publication_is_dropped`,
  `_consistent_expiry_is_kept`.
- SRC-016: `SRC_016_jobicy_status_maps_active_closed_unknown`, `_jobicy_closed_and_missing_ids`,
  `_status_batches_at_most_100`, `_status_has_its_own_rate_limit`, `_status_failures_are_typed`,
  `_status_policy_matches_the_capability` *(suite)*, `_closure_capabilities_match_catalog`.
- APP-009: `APP_009_closed_posting_shows_notice_and_changes_nothing`, `_shows_closed_notice` (Web),
  `_open_posting_has_no_notice` (Web).
- Revisión independiente (Contrato): sin hallazgos bloqueantes; una advertencia menor sobre
  `ClosureReason` como `varchar(20)` sin check-constraint (→ TD-016).

### Pendiente
- **TD-016** — `ClosureReason` persiste como `character varying(20)` sin check-constraint: si una
  migración futura renombra un valor del enum, filas viejas fallarían al materializar.
- **TD-017** — Revisión visual en el navegador de las pantallas de JF-010 (ver TD-009).
