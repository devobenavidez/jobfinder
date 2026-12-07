# JF-006 — Postulaciones

- **Nivel:** Contrato — no se describe sin decidir (estados, snapshot, qué cuenta como cambio, cómo
  se marca); toca los datos del usuario que no se pueden volver a pedir a una fuente y los términos de
  Get on Board (T&C §7.1: quitar en 24 h lo que su API ya no devuelve); varias sesiones en backend,
  migración y frontend.
- **Estado:** Cerrado
- **Fecha:** 2026-12-07
- **Módulos:** Applications | Jobs | Web
- **ADRs:** ADR-010 (snapshot de la postulación según la política de caché de la fuente)

---

## 1. Qué se pidió

### Problema
Después de aplicar a una oferta no hay dónde registrar la postulación ni seguir en qué va, y las
que no responden se olvidan.

### Comportamiento esperado
- En la tarjeta de resultados, junto a cada enlace "Aplicar en <fuente> ↗", el usuario pulsa
  **"Marcar como postulada"** después de aplicar. Se crea la postulación con la fuente y el enlace
  desde el que aplicó, el perfil y la versión con que buscó, la etiqueta de CV del perfil, la fecha y
  el snapshot de la oferta. La tarjeta queda "Postulada" en esa búsqueda y en las siguientes.
- También se registran **a mano** las postulaciones hechas fuera de la app (por ejemplo, LinkedIn).
- Estados: **Postulada** (inicial) → **En proceso** (contactaron, entrevistas o pruebas) →
  **Oferta** → finales **Aceptada**, **Rechazada** (la empresa dijo que no) o **Retirada** (el
  usuario desistió). Cada cambio queda en el historial con fecha y nota opcional.
- **"Sin respuesta"** es una marca, no un estado: aparece cuando una postulación en Postulada o En
  proceso lleva N días sin cambios. Nunca archiva ni elimina.
- Pantalla **"Postulaciones"** en el menú (junto a Perfiles):
  1. Lista ordenada por último cambio: título, empresa, fuente, estado, días desde el último cambio
     y la marca "Sin respuesta". Filtros por estado, perfil, "Sin respuesta" y "Archivadas". Botón
     "Nueva postulación" para registrar a mano.
  2. Detalle: lo guardado de la oferta (o el aviso de contenido retirado de Get on Board), enlace,
     fuente, perfil y versión, etiqueta de CV, historial de estados y notas con fecha; acciones
     cambiar estado, agregar nota, reabrir, archivar o desarchivar, y eliminar con confirmación.
  3. Formulario manual: título, empresa y fecha (por defecto hoy) obligatorios; URL, fuente como
     texto libre ("LinkedIn"), etiqueta de CV, perfil y una descripción pegada por el usuario,
     opcionales.
- En los resultados, la tarjeta de una oferta ya postulada lleva la insignia **"Postulada (Estado)"**
  con enlace a la postulación, aunque vuelva en otra búsqueda. No se marca dos veces: el botón lleva
  a la existente.

### Reglas

- **APP-001** — "Marcar como postulada" se hace desde el enlace de una fuente en la tarjeta de
  resultados y crea la postulación con la fuente y el enlace desde el que se aplicó, el perfil y la
  versión de la búsqueda, la etiqueta de CV del perfil, la fecha y el snapshot de la oferta (APP-007).
  Una oferta (grupo) se marca una sola vez: si ya hay postulación, se lleva a ella.
- **APP-002** — Se puede registrar una postulación a mano: título, empresa y fecha obligatorios
  (fecha por defecto hoy); URL, fuente como texto libre, etiqueta de CV, perfil y descripción pegada
  por el usuario, opcionales.
- **APP-003** — Una postulación en Postulada o En proceso sin cambios por N días se marca "Sin
  respuesta". N viene del perfil ("Días para 'sin respuesta'"; 21 si la postulación no tiene
  perfil). Solo un cambio de estado o una nota agregada a mano reinician el reloj; archivar, editar
  la etiqueta de CV o corregir un dato no. La marca se calcula al leer, se quita sola con el
  siguiente cambio y nunca archiva ni elimina.
- **APP-004** — Estados: Postulada (inicial), En proceso, Oferta y los finales Aceptada, Rechazada y
  Retirada. Desde Postulada, En proceso u Oferta se pasa a cualquier estado posterior o final. Un
  estado final no cambia, salvo "Reabrir", que vuelve al estado anterior. Cada cambio queda en el
  historial con fecha y nota opcional.
- **APP-005** — Archivar saca la postulación de la lista activa sin perder nada (estado, historial,
  snapshot); se ve con el filtro "Archivadas" y se puede desarchivar.
- **APP-006** — Eliminar borra para siempre la postulación con su historial y su snapshot, solo por
  acción explícita del usuario con una confirmación en la página ("Sí, eliminar definitivamente").
  Nada lo hace solo: ni el retiro de Get on Board (JOB-011), ni "Sin respuesta", ni ningún proceso
  archiva o elimina una postulación. Las ejecuciones de búsqueda no se tocan.
- **APP-007** — Snapshot según los términos de la fuente: de una fuente sin antigüedad máxima se
  guarda completo (título, empresa, descripción, ubicación, salario y enlaces). De una fuente con
  antigüedad máxima (Get on Board, 24 h) se guardan solo el título y la empresa, **prellenados y
  confirmados o editados por el usuario como dato suyo**, el enlace y la fecha; la descripción, el
  salario y la ubicación se ven mientras la oferta siga vigente y después la postulación dice
  "Oferta de Get on Board: contenido retirado según sus términos".
- **APP-008** — En los resultados, una oferta ya postulada lleva la insignia "Postulada (Estado)" con
  enlace a la postulación, en esa búsqueda y en las siguientes.

### Criterios de aceptación
- [ ] Desde una tarjeta de resultados se marca una oferta como postulada; la postulación guarda
      fuente, enlace, perfil y versión, etiqueta de CV, fecha y snapshot.
- [ ] Marcar otra vez la misma oferta (aunque llegue por otra fuente o en otra búsqueda) lleva a la
      postulación existente.
- [ ] Se registra una postulación a mano con solo título, empresa y fecha.
- [ ] Una postulación pasa por los estados permitidos; un estado final solo cambia con "Reabrir";
      el historial muestra cada cambio con fecha y nota.
- [ ] Con N = 14 y el reloj 15 días después del último cambio, la postulación aparece "Sin
      respuesta"; una nota nueva la quita; archivarla no.
- [ ] Archivar y desarchivar conservan todo; eliminar pide confirmación y borra todo.
- [ ] Una postulación de Get on Board guarda solo título y empresa confirmados, enlace y fecha;
      pasadas 24 h sin confirmar, el detalle muestra el aviso de contenido retirado y la postulación
      sigue intacta.
- [ ] Ninguna postulación se archiva ni se elimina sola (retiro de JOB-011, "Sin respuesta").
- [ ] Una oferta postulada muestra "Postulada (Estado)" en búsquedas posteriores.

### Fuera de alcance
- Avisos o notificaciones de "Sin respuesta": JF-009 (búsqueda programada y notificación de Windows).
- Dashboard de embudo: JF-011. Análisis del agente sobre la oferta: JF-007.
- Adjuntar el archivo del CV (solo la etiqueta de texto).
- Detectar que una postulación manual es la misma que una oferta de la búsqueda.
- Recordatorios, fechas de entrevistas y contactos.

### Dudas abiertas
<!-- Vacío. -->

---

## 2. Diseño

### Enfoque
Módulo `Applications` con vertical slices (architecture.md §4). Una postulación apunta al **grupo**
de la oferta (`group_id`, que sobrevive al retiro por su identidad, JF-005) y guarda en sí misma lo
que puede guardar; **no tiene clave foránea a `job_postings`**, que JOB-011 borra. El snapshot se
arma en el servidor desde la oferta guardada según el `CachePolicy` de su fuente (APP-007): fuente
sin `MaxAge` → snapshot completo; con `MaxAge` → solo título y empresa enviados por el usuario,
enlace y fecha. El detalle de una postulación de fuente con `MaxAge` lee el contenido vivo de
`job_postings` (vigente según JOB-011) y, si ya no está, muestra el aviso. Estados y transiciones en
una función pura; "Sin respuesta" se calcula al leer con `TimeProvider` y la fecha del último
cambio que cuenta (`last_activity_at`). Los resultados de una ejecución (`RunResultItem`) suman la
postulación del grupo (id y estado) para la insignia. Frontend: `ApplicationsStore` (SignalStore),
páginas lista, detalle y formulario, y el botón e insignia en la tarjeta de resultados.

### Superficie
| Método | Ruta | Propósito |
|---|---|---|
| `POST` | `/api/applications/from-posting` | Marcar como postulada desde un resultado (APP-001, APP-007); 409 con la existente si el grupo ya tiene |
| `POST` | `/api/applications` | Registrar a mano (APP-002) |
| `GET` | `/api/applications` | Lista con filtros `status`, `profileId`, `stale`, `archived` (APP-003, APP-005) |
| `GET` | `/api/applications/{id}` | Detalle con historial y snapshot o aviso (APP-007) |
| `POST` | `/api/applications/{id}/status` | Cambiar estado con nota opcional (APP-004) |
| `POST` | `/api/applications/{id}/notes` | Agregar nota (APP-003) |
| `POST` | `/api/applications/{id}/reopen` | Reabrir un estado final (APP-004) |
| `PATCH` | `/api/applications/{id}` | Editar etiqueta de CV y datos propios (no reinicia el reloj) |
| `POST` | `/api/applications/{id}/archive` · `/unarchive` | Archivar y desarchivar (APP-005) |
| `DELETE` | `/api/applications/{id}` | Eliminar (APP-006) |
| `GET` | `/api/runs/{runId}` | (cambia) cada resultado trae `application: { id, status } \| null` (APP-008) |

### Datos
Migración nueva, **no destructiva** (solo crea tablas):
- `applications`: `id`, `origin` (search/manual), `group_id` (nulo en manuales; índice único
  parcial: una postulación por grupo), `source_id` y `source_name`, `apply_url`, `title`, `company`,
  `profile_id` y `profile_version` (FK a la versión del perfil, nulos en manuales sin perfil),
  `cv_label`, `applied_at`, `status`, `last_activity_at`, `archived_at`, `snapshot` (`jsonb`, nulo
  para fuentes con `MaxAge`), `created_at`.
- `application_events`: `id`, `application_id` (FK, cascada solo al eliminar la postulación),
  `at`, `kind` (status/note/reopen), `from_status`, `to_status`, `note`.
- Nada de JF-005 se borra ni se transforma; `PostingRetirement` no toca estas tablas.

### Plan de tests
| Regla / criterio | Test |
|---|---|
| APP-001 | `APP_001_mark_applied_stores_source_link_profile_version_and_cv` · `APP_001_same_group_is_marked_once` · `APP_001_mark_applied_button_creates_application` (Web) |
| APP-002 | `APP_002_manual_application_requires_title_company_and_date` · `APP_002_manual_form_creates_application` (Web) |
| APP-003 | `APP_003_marks_stale_after_n_days_without_change` · `APP_003_note_or_status_change_resets_the_clock` · `APP_003_archive_or_edit_does_not_reset_the_clock` · `APP_003_manual_without_profile_uses_21_days` · `APP_003_final_states_are_never_stale` |
| APP-004 | `APP_004_allowed_transitions` · `APP_004_final_state_changes_only_by_reopen` · `APP_004_history_records_each_change_with_note` |
| APP-005 | `APP_005_archive_keeps_everything_and_hides_from_active` |
| APP-006 | `APP_006_delete_removes_application_and_history` · `APP_006_delete_asks_for_confirmation` (Web) · `APP_006_retirement_and_staleness_never_remove_applications` |
| APP-007 | `APP_007_source_without_max_age_keeps_full_snapshot` · `APP_007_getonbrd_keeps_only_user_confirmed_title_and_company` · `APP_007_getonbrd_content_shown_while_current_then_notice` · `APP_007_shows_retired_content_notice` (Web) |
| APP-008 | `APP_008_run_results_carry_the_group_application` · `APP_008_card_shows_applied_badge` (Web) |

### Riesgos
- **ADR requerido** (ADR-010, aceptado 2026-12-07): qué guarda el snapshot de una postulación según el `CachePolicy` de
  la fuente, y que título y empresa confirmados por el usuario son su dato y no una copia de la API.
  Amplía `docs/architecture.md` §5 ("Las postulaciones guardan snapshot").
- El retiro de JOB-011 borra `job_postings`: si una postulación tuviera FK a esa tabla, se perdería
  o bloquearía el retiro. Por eso apunta al grupo y guarda lo suyo.
- "Reabrir" vuelve al estado anterior: se toma del historial, que entonces no se puede editar.

---

## 3. Bitácora de construcción

### 2026-12-07
- Hecho:
  - Persistencia: `Applications/ApplicationEntities.cs` (postulación, evento, estados, origen) y su
    configuración; migración `20261207174759_AddApplications`, que solo crea tablas: `applications`
    con índice único parcial por `group_id` y FK a `(perfil, versión)` con `Restrict`, y
    `application_events` con cascada solo desde la postulación. **No aplicada todavía a la base
    local**: se mostró y espera confirmación.
  - `Modules/Applications`:
    - `ApplicationStates`: transiciones, "Reabrir" desde el historial y "Sin respuesta", como
      funciones puras;
    - `ApplicationEndpoints`, `ApplicationReads`, `ApplicationProblems` y validadores;
    - las 11 rutas de *Superficie*. Un 409 de `from-posting` lleva `applicationId`.
  - `Jobs`:
    - `RunResultItem.Application` para la insignia (APP-008);
    - `PostingLink.ContentExpires` (la fuente fija `MaxAge`, así la web pide confirmar título y
      empresa);
    - `SourceTerms.MaxAgeOf`, el mismo criterio de vigencia que JOB-011, usado por el detalle de la
      postulación.
  - Web:
    - cliente regenerado;
    - `applications/` con store, lista con filtros, detalle con historial y acciones, eliminación
      con confirmación en la página y formulario manual;
    - rutas y "Postulaciones" en el menú;
    - en la tarjeta de resultados, "Marcar como postulada" por enlace (con confirmación de título y
      empresa si la fuente expira) e insignia "Postulada (Estado)".
  - Detalles de construcción que la spec no fijaba:
    - N de "Sin respuesta" sale de la **versión vigente** del perfil, así cambiarlo en el perfil
      aplica a sus postulaciones;
    - "Sin respuesta" = `ahora − último cambio ≥ N días`, solo en Postulada o En proceso;
    - el contenido vivo de Get on Board se busca por `group_id` + `source_id`, sin guardar además
      el id externo. El `apply_url` sí contiene ese slug: se acepta como "enlace para aplicar",
      igual que en ADR-010;
    - una fecha manual no puede ser futura.
- Tests:
  - API: `APP_001_mark_applied_stores_source_link_profile_version_and_cv` ·
    `APP_001_same_group_is_marked_once` · `APP_002_manual_application_requires_title_company_and_date` ·
    `APP_003_note_or_status_change_resets_the_clock` · `APP_003_archive_or_edit_does_not_reset_the_clock` ·
    `APP_003_manual_without_profile_uses_21_days` · `APP_004_final_state_changes_only_by_reopen` ·
    `APP_004_history_records_each_change_with_note` · `APP_005_archive_keeps_everything_and_hides_from_active` ·
    `APP_006_delete_removes_application_and_history` · `APP_006_retirement_and_staleness_never_remove_applications` ·
    `APP_007_source_without_max_age_keeps_full_snapshot` · `APP_007_getonbrd_keeps_only_user_confirmed_title_and_company` ·
    `APP_007_getonbrd_content_shown_while_current_then_notice` · `APP_008_run_results_carry_the_group_application`.
  - Unitarios: `APP_004_allowed_transitions` · `APP_004_reopen_returns_to_the_state_before_the_final_one` ·
    `APP_003_marks_stale_after_n_days_without_change` · `APP_003_final_states_are_never_stale`.
  - Web: `APP_001_mark_applied_button_creates_application` ·
    `APP_007_expiring_source_asks_to_confirm_title_and_company` · `APP_008_card_shows_applied_badge` ·
    `APP_002_manual_form_creates_application` · `APP_006_delete_asks_for_confirmation` ·
    `APP_007_shows_retired_content_notice` · `APP_004_history_shows_each_change_with_note`.
  - Todos pasan.
  - El código se escribió antes que los tests, así que no hubo RED previo. En su lugar, se mutó la
    regla y se vio fallar su test: 7 mutaciones de backend (APP-001, 003, 007 y 008) y 3 de web
    (APP-006 y 007), todas detectadas.
- verify: `pwsh scripts/verify.ps1` → exit 0 (338 tests .NET con integración, 45 web).
- Falta / retomar en:
  - aplicar `AddApplications` a la base local cuando el usuario confirme;
  - revisión visual en el navegador;
  - `/odd-verify JF-006`, con revisión independiente por ser Contrato.

### 2026-12-07 (correcciones de la verificación)
- Hecho, según la revisión independiente de `/odd-verify`:
  - Ya no hay 500 por largos:
    - el título y la empresa que vienen de la fuente se recortan a 300;
    - `apply_url` pasa a `text` sin largo (el enlace se guarda tal cual, JOB-008);
    - la URL manual se valida hasta 2000.
  - Fecha manual: la API tolera un día sobre la fecha UTC porque no conoce la zona del usuario. La
    web limita a hoy local (`max` y validador). Ver *Enmiendas*.
  - "Sin respuesta" de una manual cuenta desde la fecha de postulación. Ver *Enmiendas*.
  - `status` obligatorio al cambiar estado: 400 en vez de tomarse como Postulada.
  - Concurrencia: `xmin` como token. Un cambio que pisa a otro responde 409
    `application-changed`, así el historial que usa "Reabrir" no queda incoherente.
  - OpenAPI: las rutas declaran sus 404 y 409.
  - La confirmación de Get on Board muestra los errores de validación de la API.
- La migración `AddApplications` se regeneró (`20261207194707`), porque no estaba aplicada en
  ninguna base. Sigue sin aplicarse a la base local. Su `Down` borra las dos tablas con las
  postulaciones: no se revierte en una base que ya las tenga.
- Tests nuevos:
  - API: `APP_001_concurrent_marks_create_one_application` ·
    `APP_001_long_source_title_and_link_are_kept_without_error` ·
    `APP_002_manual_rejects_future_date_and_long_url` ·
    `APP_003_manual_clock_starts_at_the_applied_date` ·
    `APP_003_stale_days_come_from_the_current_profile_version` · `APP_004_status_is_required` ·
    `APP_004_concurrent_changes_do_not_both_apply` · `APP_005_list_filters_by_status_and_profile`.
  - Web: `APP_002_manual_form_rejects_a_future_date` ·
    `APP_007_confirmation_shows_api_validation_errors`.
  - Ampliados: APP-007 comprueba que el historial no guarda contenido, APP-006 (web) el texto
    "Sí, eliminar definitivamente" y APP-002 (web) el `max` de la fecha.
  - Todos pasan. Se mutaron 4 comportamientos nuevos y su test falló en todos.
- verify: `pwsh scripts/verify.ps1` → exit 0 (346 tests .NET con integración, 47 web).
- Falta / retomar en: aplicar la migración local, revisión visual y `/odd-close JF-006`.

### 2026-12-07 (revisión visual, TD-013)
- Hecho: recorrido en Chrome (claro, oscuro, 500 px) de resultados → marcar desde Get on Board con
  confirmación → insignia → lista → nueva manual → detalle → cambio de estado con nota → Rechazada →
  Reabrir → confirmación de eliminar (cancelada). Sin errores en consola ni scroll horizontal.
- Corregido: fecha manual un día antes (medianoche UTC), insignia "Postulada (Postulada)",
  "hace 0 días" → "hoy" / "hace 1 día", y el botón de eliminar definitivamente pasa a rojo
  (`error-solid`, AA en ambos temas, comprobado por `theme-check`).
- Tests: `APP_003_manual_date_is_midnight_in_the_user_time_zone` (rojo con UTC, verde con hora
  local) · `APP_008_badge_does_not_repeat_the_initial_state` · `days_since_activity_reads_as_words`.
- Quedan como TD-015 las mejoras de diseño que no son errores.

---

## 4. Enmiendas

### 2026-12-07 — Reloj de "Sin respuesta" en las manuales y fecha "no posterior a hoy" (secciones: 1/2)
La revisión independiente encontró dos puntos que la spec no fijaba:
- **APP-003:** en una postulación manual, los N días cuentan desde la **fecha de postulación** si
  es anterior al registro. Registrar hoy una postulación de LinkedIn de hace 25 días (sin perfil)
  la muestra "Sin respuesta" de inmediato. El historial sigue diciendo cuándo se registró.
- **APP-002:** la fecha no puede ser posterior a hoy. La web lo limita con la fecha local; la API,
  que no conoce la zona del usuario, tolera un día sobre la fecha UTC.
- Diseño: `apply_url` sin largo máximo; dos cambios simultáneos a la misma postulación no se
  aplican los dos (409 `application-changed`); `status` obligatorio al cambiar estado.

### 2026-12-07 — Revisión visual (TD-013): fecha manual en hora local e insignia sin repetición (secciones: 1/2)
- **APP-002/APP-003:** la fecha de una postulación manual es la **medianoche local** de ese día
  (la API corre en la máquina del usuario), guardada en UTC. Con medianoche UTC, en Bogotá el 1 de
  noviembre se mostraba como 31 de octubre.
- **APP-008:** en el estado inicial la insignia dice solo "Postulada" (no "Postulada (Postulada)");
  en los demás, "Postulada (Estado)".

---

## 5. Cierre
- **Implementado:**
  - Módulo `Applications`: tablas `applications` y `application_events` (migración
    `20261207194707_AddApplications`, aplicada en la base local el 2026-12-07) y 11 rutas bajo
    `/api/applications`.
  - "Marcar como postulada" desde el enlace de una fuente, una vez por grupo (índice único y 409 con
    la existente).
  - Alta manual con fecha no posterior a hoy.
  - Estados con transiciones hacia adelante, "Reabrir" desde el historial y control de
    concurrencia (`xmin`).
  - "Sin respuesta" calculado al leer, con N de la versión vigente del perfil (21 sin perfil); en
    las manuales corre desde la fecha de postulación.
  - Archivar, desarchivar y eliminar con confirmación. Nada lo hace solo; el retiro de JOB-011 no
    toca postulaciones.
  - Snapshot según `CachePolicy` (ADR-010): completo sin `MaxAge`; con `MaxAge`, solo título y
    empresa confirmados, enlace y fecha, contenido vivo mientras sea vigente y después el aviso.
  - Resultados: insignia "Postulada (Estado)" (`RunResultItem.Application`) y `PostingLink.ContentExpires`.
  - Web: pantalla "Postulaciones" (lista con filtros, detalle con historial y acciones, formulario
    manual) y botón y confirmación en la tarjeta de resultados.
- **Verificado:**
  - APP-001 a APP-008, cada una con los tests de `docs/rules/applications.md`: 23 de API e
    integración, 4 unitarios y 9 web, todos verdes.
  - Las mutaciones de la regla (11 en backend, 3 en web) hicieron fallar su test.
  - Revisión independiente de `/odd-verify` (Contrato): sin bloqueantes. Sus 3 advertencias y 6
    sugerencias quedaron aplicadas (ver *Enmiendas* y *Bitácora*).
  - `pwsh scripts/verify.ps1` → exit 0 (346 tests .NET con integración, 47 web).
- **Pendiente:**
  - TD-013: revisión visual en el navegador de las pantallas de JF-006.
  - TD-014: el `applicationId` del 409 no está tipado en el OpenAPI.
