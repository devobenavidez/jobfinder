# JF-007 — Puente al agente: análisis de encaje por oferta

- **Nivel:** Contrato — introduce el esquema JSON de salida del agente (contrato con un consumidor
  externo), su plantilla versionada y requiere versionado explícito; el determinismo del prompt es
  invariante central (CLAUDE.md). Necesita ADR nuevo (ADR-012) de versionado de plantillas y
  esquemas de salida.
- **Estado:** En diseño
- **Fecha:** 2026-12-08
- **Módulos:** AgentBridge | Jobs | Applications | Web
- **ADRs:** ADR-004 (puente por archivos), ADR-008 (patrón de esquema desde record), ADR-012 (versionado de plantillas y esquemas de salida)

---

## 1. Qué se pidió

### Problema
Selrole hace bien lo determinista (filtrar, puntuar, agrupar). No sabe decir si tu perfil **encaja**
con una oferta, qué del perfil responde a la oferta y qué le falta. La API de Claude cuesta; el
usuario ya corre Claude Code localmente. Hace falta un puente: Selrole prepara el trabajo
(determinista), el agente local analiza (probabilista) y Selrole valida y guarda la respuesta.

### Comportamiento esperado
- Desde la tarjeta de una oferta en resultados, o desde el detalle de una postulación, el usuario
  pulsa **"Analizar con mi agente"**. Selrole crea un archivo de prompt en `agent/inbox/` con rutas
  absolutas y una fila `Pendiente` en la base. La tarjeta pasa a "Esperando al agente…".
- El agente del usuario (Claude Code con un skill del proyecto, o un pegado manual) lee el prompt,
  analiza, escribe el resultado en `agent/outbox/<id>.result.json` y, al terminar, crea
  `agent/outbox/<id>.done`.
- Selrole detecta el `.done`, valida el JSON contra el esquema de la plantilla, lo guarda y mueve
  los archivos a `agent/archive/<yyyy-MM>/`. La tarjeta muestra el **veredicto** (Fuerte / Parcial /
  Débil) y un enlace al detalle.
- Si el perfil cambia de versión, el análisis viejo sigue visible con su etiqueta; un botón
  "Re-analizar con el perfil vN" crea uno nuevo. Pedir "Re-analizar" sin cambio de versión pide
  confirmación y reemplaza el existente.
- Siempre hay una vía manual: copiar el prompt y pegar el JSON del resultado en un modal; la misma
  validación de esquema aplica.

### Reglas

- **AGT-001** — El prompt es determinista: misma entrada produce el mismo texto exacto. Perfil
  (versión vigente), oferta (grupo, con el contenido de sus fuentes ordenado por `SourceId`) y
  versión de plantilla van en el prompt con orden estable, sin fechas ni GUIDs incrustados. El
  `sha256` del texto se guarda; misma combinación → mismo hash. Es el invariante central
  (CLAUDE.md): romperlo invalida comparaciones y re-análisis.

- **AGT-002** — El esquema de salida se genera desde un record C# y un test exige que coincida.
  `AgentAnalysisResult` (record) → `agent/schemas/match.v<N>.schema.json` con `JsonSchemaExporter`.
  Mismo patrón de ADR-008. Un test falla si el archivo y lo que genera el código no coinciden.

- **AGT-003** — Lo que no valida contra el esquema se rechaza, nunca se guarda a medias. El
  resultado inválido va a `agent/rejected/<yyyy-MM>/` con un `.error.txt` al lado explicando por
  qué, y la fila queda en `Rechazado` con la razón. Nada parcial entra a la base.

- **AGT-004** — Versiones de plantilla y de esquema evolucionan como ADR-008. Agregar un campo
  opcional al esquema mantiene `v<N>` y regenera el archivo. Quitar, renombrar, volver obligatorio,
  restringir valores o cambiar el prompt de forma incompatible crea `v<N+1>`; los esquemas y
  plantillas anteriores se conservan. Un análisis guardado conserva su `template_version` y nunca
  se reinterpreta.

- **AGT-005** — Un análisis por `(grupo, versión de perfil, versión de plantilla)`. Si ya existe
  `Listo` para esa combinación, "Analizar" devuelve el existente sin volver a generar el prompt. Si
  existe `Pendiente`, devuelve el pendiente (no duplica el inbox). "Re-analizar" sin cambio de
  versión requiere confirmación explícita y borra la fila previa (acción explícita del usuario,
  igual que APP-006).

- **AGT-006** — El puente nunca toca postulaciones ni ejecuciones. Guardar un análisis no cambia
  el estado de una postulación, no la archiva, no reinicia el reloj de "Sin respuesta" (APP-003),
  no toca el historial (APP-004) ni el snapshot (APP-007). Tampoco modifica los resultados o
  conteos de la búsqueda (JOB-001).

- **AGT-007** — El prompt lleva paths absolutos y la señal de fin es un archivo `.done` al lado.
  Selrole genera `agent/inbox/<id>.prompt.md` con las rutas absolutas del inbox y del outbox
  esperado. El agente escribe `agent/outbox/<id>.result.json` y, cuando termina, crea
  `agent/outbox/<id>.done` (vacío). El watcher solo procesa resultados con su `.done`.

- **AGT-008** — Archivo procesado se mueve a `agent/archive/<yyyy-MM>/`. Al llegar el `.done`,
  Selrole guarda el resultado en `agent_analyses` (transaccional en la base) y luego mueve inbox +
  result + `.done` a `archive/<yyyy-MM>/` en ese orden. Si el movimiento falla a mitad, la fila ya
  está `Listo`: el barrido periódico limpia los restos. Si falló la validación, va a
  `rejected/<yyyy-MM>/` con su `.error.txt`.

- **AGT-009** — Cancelar un análisis `Pendiente` borra la fila y el archivo del inbox si aún
  existe. Es acción explícita del usuario. Si por carrera el `.done` llega al mismo tiempo que el
  cancelado, la cancelación gana: `inbox + result + .done` van a `archive/deleted/<yyyy-MM>/` (no
  se pierde el trabajo del agente, pero no entra a la base).

- **AGT-010** — El prompt es un snapshot autocontenido. Lleva toda la información que el agente
  necesita: la oferta completa con el contenido de sus fuentes (título, empresa, descripción,
  países, modalidad, seniority, salario, enlaces) y el perfil completo en su versión. No
  referencia URLs ni archivos externos que el agente deba abrir. Si la oferta se retira (JOB-011)
  o cierra (JOB-016) después de generar el prompt, el inbox no se re-escribe: el análisis se hace
  con el estado capturado.

- **AGT-011** — Camino manual: copiar prompt y pegar resultado. Desde la tarjeta de un análisis
  `Pendiente`, el usuario puede copiar el prompt (idéntico al archivo del inbox) y, cuando su
  agente le responde, pegar el JSON en el mismo modal. El pegado pasa por la misma validación de
  esquema (AGT-003); valida → `Listo`, falla → `Rechazado`.

### Criterios de aceptación

- [ ] **Disparo desde resultados:** en la tarjeta de una oferta no analizada hay "Analizar con mi
      agente". Al pulsar se crea `agent/inbox/<id>.prompt.md` con rutas absolutas y una fila
      `Pendiente` en `agent_analyses`; la tarjeta pasa a "Esperando al agente…".
- [ ] **Disparo desde postulación:** el mismo botón existe en el detalle de postulación. El
      análisis se asocia al perfil vigente del momento del pedido, no al que estaba cuando se
      marcó la postulación.
- [ ] **Determinismo:** generar el prompt dos veces para el mismo `(grupo, perfil-versión,
      plantilla-versión)` produce exactamente el mismo texto y el mismo `sha256`. El orden de las
      fuentes dentro del bloque de la oferta, el orden de los campos del perfil y el orden de
      cualquier lista son estables. Un pedido desde resultados y uno desde postulación, para la
      misma combinación, dan el mismo prompt.
- [ ] **Paths absolutos en el prompt:** el `.prompt.md` incluye las rutas absolutas de
      `inbox/<id>.prompt.md` y `outbox/<id>.result.json`, más una instrucción explícita de crear
      `outbox/<id>.done` al terminar. Puede verificarse abriendo el archivo generado.
- [ ] **Procesado automático:** al escribir `outbox/<id>.result.json` y luego `outbox/<id>.done`,
      Selrole recoge el resultado en segundos (watcher) y la tarjeta muestra el veredicto y el
      enlace "Ver análisis".
- [ ] **Procesado al arrancar:** si Selrole estaba apagado cuando el agente escribió el resultado,
      al iniciar la API barre `outbox/` y los `.done` pendientes se procesan.
- [ ] **Rechazo de JSON inválido:** un `result.json` que no valida contra `match.v1.schema.json`
      deja la fila en `Rechazado` con la razón, mueve `inbox + result + .done` a
      `agent/rejected/<yyyy-MM>/` y escribe `<id>.error.txt`. Nada parcial queda en la base.
- [ ] **Re-analizar sin cambio de versión:** el botón pide confirmación ("Vas a reemplazar el
      análisis previo") y, al confirmar, borra la fila anterior y arranca otra `Pendiente`.
- [ ] **Re-analizar por cambio de versión:** si el perfil subió de `vN` a `vN+1` (o la plantilla
      subió), la tarjeta muestra el análisis viejo con la etiqueta "Analizado con perfil vN /
      plantilla v1" y ofrece "Analizar con vN+1". El análisis viejo sigue existiendo (histórico
      por combinación).
- [ ] **Modo manual:** desde la tarjeta "Pendiente" se puede copiar el prompt al portapapeles y
      pegar el JSON del resultado en el mismo modal. El pegado valida contra el mismo esquema
      (`Listo` o `Rechazado` con la razón).
- [ ] **Cancelar pendiente:** cancelar un `Pendiente` borra la fila; si el archivo del inbox
      todavía existe, se mueve a `agent/archive/deleted/<yyyy-MM>/`. Si el `.done` llega al mismo
      tiempo, el conjunto (inbox + result + .done) va a `deleted/`.
- [ ] **Postulaciones intactas:** pedir, recibir o rechazar un análisis no cambia el estado de una
      postulación, no la archiva, no toca el reloj de "sin respuesta" ni el historial.
- [ ] **Resultados de búsqueda intactos:** los conteos de "nuevas", el puntaje y las marcas de la
      ejecución no cambian al analizar ofertas.
- [ ] **Snapshot:** un análisis realizado antes de que la oferta se retire (JOB-011) o cierre
      (JOB-016) sigue siendo legible con los datos que había al momento del prompt; no se
      re-escribe el inbox cuando el estado de la oferta cambia.
- [ ] **Trazabilidad visible:** la vista de detalle de un análisis muestra la plantilla usada, la
      versión del perfil, el `prompt_sha256` y las fechas de pedido y de completado.
- [ ] **Esquema generado desde código:** el archivo `agent/schemas/match.v1.schema.json` coincide
      con lo que genera `JsonSchemaExporter` sobre el record `AgentAnalysisResult`. Si no coincide,
      `verify.ps1` falla (test `AGT_002_schema_matches_generated`).
- [ ] **Archive crece, no se poda solo:** `agent/archive/<yyyy-MM>/` acumula inbox + result +
      `.done` procesados con éxito; nada se borra sin acción explícita. La limpieza mensual queda
      como JF futuro o script.

### Fuera de alcance
- Cartas de presentación adaptadas (`cover.v1`): otro JF.
- Análisis masivo ("analiza las N nuevas"): otro JF.
- Perfil desde CV: ya es JF-014.
- Adaptador HTTP a la API de Claude: queda sembrado por `IAgentBridge` para un JF futuro si cambia
  la restricción de costo.
- Que el agente abra URLs, archivos externos o la base: el prompt es autocontenido (AGT-010).
- Limpieza automática de `agent/archive/`: otro JF / script.
- Métricas o dashboard de análisis (tasa de aceptación, tiempo medio…): otro JF.

### Dudas abiertas
1. **Transporte UI para "resultado llegó":** polling cada N segundos vs SignalR/SSE. Decisión al
   implementar en `/odd-build`.
2. **Formato exacto del `.prompt.md`:** qué secciones lleva, orden, cómo se marca el esquema de
   salida requerido. Se afina con la primera plantilla que de verdad funcione con Claude Code.
3. **"Ver análisis" como drawer o página:** detalle de UX, se decide al implementar.

---

## 2. Diseño

### Enfoque
Módulo `AgentBridge` en `src/JobFinder.Modules/AgentBridge/`. Puerto `IAgentBridge` (ADR-004).
Request lado Selrole: handler construye el prompt desde una plantilla `agent/templates/match.v1.md`
+ datos (perfil + oferta congelados), calcula `sha256`, inserta fila `Pendiente` en
`agent_analyses` (clave compuesta por grupo + perfil-versión + plantilla-versión) y escribe el
`.prompt.md` en `agent/inbox/` con rutas absolutas. Respuesta lado agente: `AgentResultWatcher`
(`BackgroundService`) escucha `agent/outbox/*.done` con `FileSystemWatcher` + barrido periódico +
barrido al arrancar; al disparar, lee el `.result.json` hermano, valida contra el esquema generado
desde el record `AgentAnalysisResult` (ADR-008 pattern con `JsonSchemaExporter`), guarda el
`jsonb` en la fila (`Listo` o `Rechazado`) y mueve los archivos a `agent/archive/<yyyy-MM>/` o
`agent/rejected/<yyyy-MM>/`. El modo manual (copiar/pegar) usa el mismo validador, sin tocar el
sistema de archivos. UI: botón "Analizar con mi agente" en tarjeta y detalle de postulación +
drawer/página de resultado + modal de pegado.

### Superficie

| Método | Ruta | Propósito |
|---|---|---|
| POST | `/api/analyses` | Pedir análisis `{groupId}` → 201 con la fila o 200 si ya existe `Listo` |
| GET  | `/api/analyses?groupId={id}` | Histórico del grupo (una fila por combinación perfil/plantilla) |
| GET  | `/api/analyses/{id}` | Detalle con el `jsonb` + metadatos (hash, versiones, fechas) |
| DELETE | `/api/analyses/{id}` | Cancelar `Pendiente` o borrar `Listo/Rechazado` (confirm en UI) |
| POST | `/api/analyses/{id}/paste` | Pegar JSON manualmente; valida y marca `Listo`/`Rechazado` |
| POST | `/api/analyses/{id}/reanalyze` | Reemplaza la fila previa y arranca `Pendiente` (confirm en UI) |

Validación con FluentValidation; 404 si el grupo o el análisis no existen; 409 si se pide un
`Pendiente` que ya existe para la combinación.

### Datos
- **Nueva tabla `agent_analyses`** (migración **aditiva**):
  - `id uuid PK` (v7).
  - `group_id uuid NOT NULL`.
  - `profile_version_id uuid NOT NULL` → `search_profile_versions.id`.
  - `template_version varchar(20) NOT NULL` (ej. `match.v1`).
  - `prompt_sha256 char(64) NOT NULL`.
  - `status varchar(20) NOT NULL` (`Pending` / `Completed` / `Rejected`).
  - `result_json jsonb NULL`.
  - `rejected_reason text NULL`.
  - `requested_at timestamptz NOT NULL`.
  - `completed_at timestamptz NULL`.
  - Índice único `(group_id, profile_version_id, template_version)`.
- No toca `applications`, `search_runs`, `job_postings`, `hidden_groups`, `blocked_companies`.
- Directorios creados al arrancar si no existen: `agent/inbox/`, `agent/outbox/`, `agent/archive/`,
  `agent/rejected/`. Siguen gitignored (arquitectura §1).

### Signaturas que importan
```csharp
public interface IAgentBridge
{
    Task<AgentRequestRef> ExportAsync(AgentRequest request, CancellationToken ct);
    IAsyncEnumerable<AgentResult> CollectAsync(CancellationToken ct);
}

public sealed record AgentAnalysisResult(
    string TemplateVersion,
    MatchVerdict Verdict,                      // Fuerte | Parcial | Débil
    IReadOnlyList<string> Fortalezas,
    IReadOnlyList<string> Brechas,
    IReadOnlyList<MatchSignal> Señales);        // { Tipo, Mensaje }
```

### Plan de tests

| Regla / criterio | Test |
|---|---|
| AGT-001 | `AGT_001_same_input_produces_same_prompt_and_hash` · `AGT_001_prompt_contains_absolute_paths` · `AGT_001_source_and_field_order_is_stable` · `AGT_001_request_from_results_and_applications_match` |
| AGT-002 | `AGT_002_schema_matches_generated` · `AGT_002_backend_rejects_what_schema_rejects` |
| AGT-003 | `AGT_003_invalid_result_is_rejected_with_reason` · `AGT_003_rejected_result_is_moved_with_error_file` · `AGT_003_nothing_partial_reaches_the_database` |
| AGT-004 | `AGT_004_old_analyses_keep_their_template_version` · `AGT_004_both_versions_coexist_after_bump` |
| AGT-005 | `AGT_005_one_analysis_per_combination` · `AGT_005_existing_listo_returns_the_same` · `AGT_005_pending_request_does_not_duplicate_inbox` |
| AGT-006 | `AGT_006_analysis_does_not_change_applications` · `AGT_006_analysis_does_not_change_run_counts_or_scores` |
| AGT-007 | `AGT_007_done_file_triggers_processing` · `AGT_007_result_without_done_is_ignored` · `AGT_007_startup_sweep_processes_pending_dones` |
| AGT-008 | `AGT_008_success_moves_inbox_result_and_done_to_archive_by_month` · `AGT_008_partial_move_leaves_row_listo_and_sweep_cleans` |
| AGT-009 | `AGT_009_cancel_pending_removes_row_and_moves_inbox_to_deleted` · `AGT_009_cancel_racing_done_moves_everything_to_deleted` |
| AGT-010 | `AGT_010_prompt_is_self_contained` · `AGT_010_retired_or_closed_posting_does_not_rewrite_inbox` |
| AGT-011 | `AGT_011_paste_valid_marks_listo` · `AGT_011_paste_invalid_marks_rejected_with_reason` |
| Web (criterios) | `AGT_005_card_shows_pending_badge` · `AGT_005_card_shows_verdict_when_listo` · `AGT_004_card_shows_version_mismatch_and_reanalyze` · `AGT_011_paste_dialog_validates` · `AGT_009_cancel_shows_confirm` |

### Riesgos
- **ADR requerido (ADR-012):** versionado de plantillas y esquemas de salida del agente
  (contrapartida de ADR-008). Sin esto, cualquier cambio futuro al esquema `match.v1` no tiene
  reglas claras y se corre el riesgo de corromper análisis guardados.
- **Determinismo frágil:** fácil romperlo si se incrusta un `Guid.NewGuid()`, `DateTimeOffset.UtcNow`
  o un orden no estable. Mitigación: test `AGT_001_same_input_produces_same_prompt_and_hash` +
  generador de prompt sin dependencias del reloj ni GUIDs nuevos.
- **Formato del `.prompt.md`:** si cambia incompatiblemente, los análisis viejos siguen siendo
  legibles (son datos en la base), pero los prompts del inbox pueden no ser interpretables por un
  agente actualizado. Lo cubre el bump de versión AGT-004.
- **Volumen:** `agent/archive/` crece. `.gitignore` ya lo cubre; la limpieza mensual queda fuera
  de alcance.

---

## 3. Bitácora de construcción

<!-- /odd-build agrega una entrada por sesión. -->

---

## 4. Enmiendas

<!-- Vacío al abrir. -->

---

## 5. Cierre
- **Implementado:**
- **Verificado:**
- **Pendiente:**
