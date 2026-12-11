# Reglas — Puente al agente (`AGT`)

Prompt determinista, esquema versionado desde un record C#, inbox/outbox local, pegado manual.
Nacen en [JF-007](../features/JF-007-puente-al-agente.md); sus *Enmiendas* fijan el detalle de
construcción (cabecera no hasheada, cuerpo hasheado, FK compuesta al perfil, panel inline en
lugar de drawer ruteable, cleanup de huérfanos fuera de alcance, contrato reducido a
`ExportAsync`).

### AGT-001 — El prompt es determinista: misma entrada produce el mismo texto exacto
Perfil (versión vigente), oferta (grupo, con el contenido de sus fuentes ordenado por `SourceId`) y
versión de plantilla van en el **cuerpo** del prompt con orden estable, sin fechas ni GUIDs
incrustados. El `prompt_sha256` es SHA-256 del cuerpo (lo que va después del primer separador
`---`); la **cabecera** (rutas absolutas del `.result.json` y del `.done`, id del análisis) NO
entra al hash, por eso `/reanalyze` puede emitir un id nuevo sin romper comparaciones. Es el
invariante central (CLAUDE.md): romperlo invalida comparaciones y re-análisis.
- **Feature:** JF-007
- **Test:** `AGT_001_same_input_produces_same_prompt_and_hash` ·
  `AGT_001_request_from_results_and_applications_match` (unit) ·
  `AGT_001_request_from_results_and_applications_match` (API) ·
  `AGT_001_prompt_contains_absolute_paths` · `AGT_001_source_and_field_order_is_stable`

### AGT-002 — El esquema de salida se genera desde un record C# y un test exige que coincida
`AgentAnalysisResult` (record) → `agent/schemas/match.v<N>.schema.json` con `JsonSchemaExporter`.
Mismo patrón de ADR-008. Un test falla si el archivo y lo que genera el código no coinciden.
- **Feature:** JF-007
- **Test:** `AGT_002_schema_matches_generated` ·
  `AGT_002_schema_closes_the_vocabularies_from_code` ·
  `AGT_002_schema_accepts_a_sample_result_and_rejects_malformed` ·
  `AGT_002_backend_rejects_what_schema_rejects` ·
  `AGT_002_valid_result_yields_normalized_json_and_record`

### AGT-003 — Lo que no valida contra el esquema se rechaza, nunca se guarda a medias
El resultado inválido va a `agent/rejected/<yyyy-MM>/` con un `.error.txt` al lado explicando por
qué, y la fila queda en `Rechazado` con la razón. Nada parcial entra a la base: `result_json`
queda `null` aunque el payload tuviera campos reconocibles.
- **Feature:** JF-007
- **Test:** `AGT_003_invalid_result_is_rejected_with_reason` ·
  `AGT_003_rejected_result_is_moved_with_error_file` ·
  `AGT_003_nothing_partial_reaches_the_database`

### AGT-004 — Versiones de plantilla y de esquema evolucionan como ADR-008 / ADR-012
Agregar un campo opcional al esquema mantiene `v<N>` y regenera el archivo. Quitar, renombrar,
volver obligatorio, restringir valores o cambiar el prompt de forma incompatible crea `v<N+1>`;
los esquemas y plantillas anteriores se conservan. Un análisis guardado conserva su
`template_version` y nunca se reinterpreta; dos análisis con plantillas distintas para la misma
combinación grupo+perfil pueden coexistir.
- **Feature:** JF-007
- **Test:** `AGT_004_old_analyses_keep_their_template_version` ·
  `AGT_004_both_versions_coexist_after_bump` ·
  `AGT_004_card_shows_version_mismatch_and_reanalyze` (Web)

### AGT-005 — Un análisis por `(grupo, versión de perfil, versión de plantilla)`
Si ya existe `Listo` para esa combinación, "Analizar" devuelve el existente sin volver a generar
el prompt. Si existe `Pendiente`, devuelve el pendiente (no duplica el inbox). "Re-analizar" sin
cambio de versión requiere confirmación explícita y borra la fila previa (acción explícita del
usuario, igual que APP-006).
- **Feature:** JF-007
- **Test:** `AGT_005_one_analysis_per_combination` ·
  `AGT_005_existing_listo_returns_the_same` ·
  `AGT_005_pending_request_does_not_duplicate_inbox` ·
  `AGT_005_different_profiles_create_different_rows` ·
  `AGT_005_reanalyze_replaces_row_and_keeps_same_hash` ·
  `AGT_005_card_shows_pending_badge_after_request` (Web) ·
  `AGT_005_card_shows_verdict_when_listo` (Web)

### AGT-006 — El puente nunca toca postulaciones ni ejecuciones
Guardar un análisis no cambia el estado de una postulación, no la archiva, no reinicia el reloj
de "Sin respuesta" (APP-003), no toca el historial (APP-004) ni el snapshot (APP-007). Tampoco
modifica los resultados o conteos de la búsqueda (JOB-001).
- **Feature:** JF-007
- **Test:** `AGT_006_analysis_does_not_change_applications` ·
  `AGT_006_analysis_does_not_change_run_counts_or_scores`

### AGT-007 — El prompt lleva paths absolutos y la señal de fin es un archivo `.done`
Selrole genera `agent/inbox/<id>.prompt.md` con las rutas absolutas del inbox y del outbox
esperado. El agente escribe `agent/outbox/<id>.result.json` y, cuando termina, crea
`agent/outbox/<id>.done` (vacío). El watcher solo procesa resultados con su `.done`. Hay un
barrido al arrancar para procesar los `.done` que llegaron mientras Selrole estaba apagado.
- **Feature:** JF-007
- **Test:** `AGT_007_done_file_triggers_processing` ·
  `AGT_007_result_without_done_is_ignored` ·
  `AGT_007_startup_sweep_processes_pending_dones`

### AGT-008 — Archivo procesado se mueve a `agent/archive/<yyyy-MM>/`
Al llegar el `.done`, Selrole guarda el resultado en `agent_analyses` (transaccional en la base)
y luego mueve inbox + result + `.done` a `archive/<yyyy-MM>/` en ese orden. Si el movimiento
falla a mitad, la fila **igual queda `Listo`** con el `jsonb` persistido — nunca se pierde el
resultado del agente por un fallo de I/O. El cleanup de los archivos huérfanos resultantes queda
para una limpieza manual o un futuro script (ver TD-018); el usuario podrá verlos en `outbox/` y
decidir. Si falló la validación, va a `rejected/<yyyy-MM>/` con su `.error.txt`.
- **Feature:** JF-007
- **Test:** `AGT_008_success_moves_inbox_result_and_done_to_archive_by_month` ·
  `AGT_008_partial_move_leaves_row_listo`

### AGT-009 — Cancelar un análisis `Pendiente` borra la fila y el archivo del inbox
Es acción explícita del usuario. Si por carrera el `.done` llega al mismo tiempo que el
cancelado, la cancelación gana: `inbox + result + .done` van a `archive/deleted/<yyyy-MM>/` (no
se pierde el trabajo del agente, pero no entra a la base).
- **Feature:** JF-007
- **Test:** `AGT_009_cancel_pending_removes_row_and_moves_inbox_to_deleted` ·
  `AGT_009_cancel_racing_done_moves_everything_to_deleted` ·
  `AGT_009_cancel_shows_confirm` (Web)

### AGT-010 — El prompt es un snapshot autocontenido
Lleva toda la información que el agente necesita: la oferta completa con el contenido de sus
fuentes (título, empresa, descripción, países, modalidad, seniority, salario, enlaces) y el
perfil completo en su versión. No referencia URLs ni archivos externos que el agente deba abrir.
Si la oferta se retira (JOB-011) o cierra (JOB-016) después de generar el prompt, el inbox no se
re-escribe: el análisis se hace con el estado capturado.
- **Feature:** JF-007
- **Test:** `AGT_010_prompt_is_self_contained` ·
  `AGT_010_retired_or_closed_posting_does_not_rewrite_inbox`

### AGT-011 — Camino manual: copiar prompt y pegar resultado
Desde la tarjeta de un análisis `Pendiente`, el usuario puede copiar el prompt (idéntico al
archivo del inbox) y, cuando su agente le responde, pegar el JSON en el mismo modal. El pegado
pasa por la misma validación de esquema (AGT-003); valida → `Listo`, falla → `Rechazado`.
- **Feature:** JF-007
- **Test:** `AGT_011_paste_valid_marks_listo` ·
  `AGT_011_paste_invalid_marks_rejected_with_reason` ·
  `AGT_011_paste_dialog_validates` (Web)

### AGT-UI — Polling adaptativo de análisis pendientes
Corre cada 3 s **sólo** mientras hay tarjetas `Pendiente` y la pestaña está visible. Con
`visibilitychange` se pausa en background y dispara un refresco inmediato al volver al
foreground. Se apaga solo cuando no quedan pendientes. Decisión documentada como enmienda de
JF-007 (2026-12-08): se descartó SignalR/SSE por ser infra cara para un evento local.
- **Feature:** JF-007
- **Test:** `AGT_UI_polling_stops_when_no_pending` · `AGT_UI_polling_pauses_on_visibility_hidden`
