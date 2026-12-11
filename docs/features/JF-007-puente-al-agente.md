# JF-007 — Puente al agente: análisis de encaje por oferta

- **Nivel:** Contrato — introduce el esquema JSON de salida del agente (contrato con un consumidor
  externo), su plantilla versionada y requiere versionado explícito; el determinismo del prompt es
  invariante central (CLAUDE.md). Necesita ADR nuevo (ADR-012) de versionado de plantillas y
  esquemas de salida.
- **Estado:** Cerrado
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
  result + `.done` a `archive/<yyyy-MM>/` en ese orden. Si el movimiento falla a mitad, la fila
  **igual queda `Listo`** con el `jsonb` persistido — nunca se pierde el resultado del agente
  por un fallo de I/O. El cleanup de los archivos huérfanos resultantes queda para una limpieza
  manual o un futuro script (fuera de alcance); el usuario podrá verlos en `outbox/` y decidir.
  Si falló la validación, va a `rejected/<yyyy-MM>/` con su `.error.txt`.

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
- [ ] **Determinismo:** el **cuerpo** del prompt (lo que entra al `sha256`, todo lo que va después
      del separador `---` tras la cabecera de instrucciones) es idéntico byte a byte para el
      mismo `(grupo, perfil-versión, plantilla-versión)`, y el `sha256` es el mismo. El orden de
      las fuentes dentro del bloque de la oferta, el orden de los campos del perfil y el orden de
      cualquier lista son estables. La cabecera (rutas absolutas, id del análisis) puede diferir
      entre un pedido y otro de la misma combinación (p. ej. tras `/reanalyze`), pero no entra al
      hash. Un pedido desde resultados y uno desde postulación dan el mismo cuerpo y el mismo hash.
- [ ] **Paths absolutos en la cabecera:** la cabecera del `.prompt.md` (antes del separador `---`)
      incluye las rutas absolutas del `.result.json` esperado y del `.done`, más una instrucción
      explícita de crear el `.done` al terminar. Puede verificarse abriendo el archivo generado.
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
1. ~~**Transporte UI para "resultado llegó":** polling cada N segundos vs SignalR/SSE.~~
   **Resuelta 2026-12-08** (ver *Enmiendas*): polling cada 3 s mientras la vista tenga tarjetas
   `Pendiente` y la pestaña esté activa; `visibilitychange` pausa en background y dispara un poll
   inmediato al volver al foreground. Sin tope de tiempo; el polling se apaga solo cuando no hay
   pendientes.
2. ~~**Formato exacto del `.prompt.md`:** qué secciones lleva, orden, cómo se marca el esquema.~~
   **Resuelta 2026-12-08** (ver *Enmiendas*): el archivo se divide en **cabecera** (instrucciones
   con rutas absolutas y id del análisis, **no hasheada**) y **cuerpo** tras un separador `---`
   (perfil → oferta → fuentes ordenadas por `SourceId` → esquema resumido, **sí hasheado**).
   `prompt_sha256` = SHA-256 del cuerpo. Esto resuelve la tensión con AGT-001 ("sin GUIDs
   incrustados"): el id del análisis cambia en `/reanalyze` pero va en la cabecera.
3. ~~**"Ver análisis" como drawer o página:** detalle de UX, se decide al implementar.~~
   **Resuelta 2026-12-08** (ver *Enmiendas*): drawer **ruteable** (`/analyses/:id` como auxiliary
   outlet). Back del navegador lo cierra, F5 lo mantiene abierto; se abre desde la tarjeta de
   resultados y desde el detalle de postulación.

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
  - `profile_id uuid NOT NULL` + `profile_version int NOT NULL` → FK compuesto a
    `search_profile_versions(profile_id, number)` (ver *Enmiendas* 2026-12-08 §2).
  - `template_version varchar(20) NOT NULL` (ej. `match.v1`).
  - `prompt_sha256 char(64) NOT NULL`.
  - `status varchar(20) NOT NULL` (`Pending` / `Completed` / `Rejected`).
  - `result_json jsonb NULL`.
  - `rejected_reason text NULL`.
  - `requested_at timestamptz NOT NULL`.
  - `completed_at timestamptz NULL`.
  - Índice único `(group_id, profile_id, profile_version, template_version)`.
- No toca `applications`, `search_runs`, `job_postings`, `hidden_groups`, `blocked_companies`.
- Directorios creados al arrancar si no existen: `agent/inbox/`, `agent/outbox/`, `agent/archive/`,
  `agent/rejected/`. Siguen gitignored (arquitectura §1).

### Signaturas que importan
```csharp
public interface IAgentBridge
{
    Task<AgentRequestRef> ExportAsync(AgentRequest request, CancellationToken ct);
}

public sealed record AgentAnalysisResult(
    string TemplateVersion,
    MatchVerdict Verdict,                     // Strong | Partial | Weak (el UI traduce a Fuerte/Parcial/Débil)
    IReadOnlyList<string> Strengths,
    IReadOnlyList<string> Gaps,
    IReadOnlyList<MatchSignal> Signals);      // { Type, Message }
```

La lectura del outbox vive en `AgentResultProcessor` (invocado por `AgentResultWatcher` y por los
tests), no en `IAgentBridge`. El puerto se mantiene minimal: lo único que el handler necesita del
puente es escribir el prompt y devolver su referencia (cambio consolidado en Fase D).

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
| AGT-008 | `AGT_008_success_moves_inbox_result_and_done_to_archive_by_month` · `AGT_008_partial_move_leaves_row_listo` |
| AGT-009 | `AGT_009_cancel_pending_removes_row_and_moves_inbox_to_deleted` · `AGT_009_cancel_racing_done_moves_everything_to_deleted` |
| AGT-010 | `AGT_010_prompt_is_self_contained` · `AGT_010_retired_or_closed_posting_does_not_rewrite_inbox` |
| AGT-011 | `AGT_011_paste_valid_marks_listo` · `AGT_011_paste_invalid_marks_rejected_with_reason` |
| Web (criterios) | `AGT_005_card_shows_pending_badge_after_request` · `AGT_005_card_shows_verdict_when_listo` · `AGT_004_card_shows_version_mismatch_and_reanalyze` · `AGT_011_paste_dialog_validates` · `AGT_009_cancel_shows_confirm` · `AGT_UI_polling_stops_when_no_pending` · `AGT_UI_polling_pauses_on_visibility_hidden` |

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

### 2026-12-08 — Fase A (fundación)
- Hecho:
  - Records + enums de AgentBridge (`AgentAnalysisResult`, `MatchVerdict`, `MatchSignal`) en
    `src/JobFinder.Modules/AgentBridge/AgentContracts.cs` con `[Description]` para guiar al agente.
  - `AgentJson` (opciones `JsonSerializerOptions` compartidas: enums como texto, `NumberHandling.Strict`).
  - Entidad `AgentAnalysis` + `AgentAnalysisStatus` en
    `src/JobFinder.Persistence/AgentBridge/`; `DbSet` agregado al `JobFinderDbContext`.
  - Configuración EF con índice único `(group_id, profile_id, profile_version, template_version)`
    y FK compuesta a `search_profile_versions`.
  - Migración `20261208230546_AddAgentAnalyses` (aditiva) generada y aplicada en local.
  - `MatchSchemaExporter` + archivo versionado `agent/schemas/match.v1.schema.json` generado
    con `JsonSchemaExporter` + transformaciones locales (const de `templateVersion`,
    `additionalProperties: false`, `maxItems`, patrones).
- Tests: `AGT_002_schema_matches_generated` · `AGT_002_schema_closes_the_vocabularies_from_code` ·
  `AGT_002_schema_accepts_a_sample_result_and_rejects_malformed` — 3/3 pasan.
- verify: no se corrió verify completo todavía; la Fase A compila y los tests A4 pasan.
- Falta / retomar en: Fase B (puerto `IAgentBridge`, `PromptBuilder` con determinismo cabecera+cuerpo,
  plantilla `agent/templates/match.v1.md`, `ResultValidator`).

### 2026-12-08 — Fase B (puerto, prompt determinista, validador)
- Hecho:
  - Puerto `IAgentBridge` + DTOs (`AgentRequest`, `AgentRequestRef`, `AgentResult`) en
    `src/JobFinder.Modules/AgentBridge/IAgentBridge.cs`.
  - Plantilla `agent/templates/match.v1.md` con placeholders `{{schemaPath}}`, `{{resultPath}}`,
    `{{donePath}}` (solo la cabecera; el cuerpo va en código tras `---`).
  - `PromptBuilder` + `AgentPaths` + `BuiltPrompt`: lee la plantilla, sustituye rutas absolutas,
    arma el cuerpo determinista (perfil con listas ordenadas `StringComparer.Ordinal`, oferta
    con fuentes ordenadas por `SourceId`, resumen del esquema), calcula SHA-256 del cuerpo.
  - `JsonSchema.Net` promovido a runtime (`Modules.csproj` + comentario en
    `Directory.Packages.props`). Sin `$id` en el esquema (choca con el registro global); regenerado.
  - `ResultValidator` + `ResultValidation`: parsea, valida contra `match.v1.schema.json` con
    mensaje legible y devuelve el record + un JSON normalizado para persistir.
- Tests: `AGT_001_same_input_produces_same_prompt_and_hash` ·
  `AGT_001_request_from_results_and_applications_match` · `AGT_001_prompt_contains_absolute_paths` ·
  `AGT_001_source_and_field_order_is_stable` · `AGT_010_prompt_is_self_contained` ·
  `AGT_002_backend_rejects_what_schema_rejects` · `AGT_003_invalid_result_is_rejected_with_reason` ·
  `AGT_002_valid_result_yields_normalized_json_and_record` — 8/8 pasan. Todo `Modules.Tests`
  sigue en verde (162/162).
- verify: sin correr el gate completo todavía (viene en /odd-verify).
- Falta / retomar en: Fase C (handlers HTTP, implementación `FileAgentBridge`, reglas de
  combinación AGT-005, cancel/reanalyze/paste, wiring en `Program.cs`).

### 2026-12-08 — Fase C1 (opciones, FileAgentBridge y wiring)
- Hecho:
  - `AgentOptions` (sección `Agent`: `BaseDirectory`, `SchemaFile`, `TemplateFile`) y
    `AgentPathsFactory.Resolve` que resuelve `AgentPaths` relativo a
    `IHostEnvironment.ContentRootPath` si la ruta base no es absoluta.
  - `AgentPaths` extendido con `ArchiveDir`, `RejectedDir`, `DeletedDir` como propiedades
    derivadas del padre de `InboxDir` (así los tests existentes siguen pasando sin tocar la
    construcción positional del record).
  - `FileAgentBridge` implementa `IAgentBridge`: `ExportAsync` crea inbox/outbox, escribe el
    `.prompt.md` con UTF-8 sin BOM y devuelve `AgentRequestRef`; `CollectAsync` hace barrido
    único del outbox (queda stub para AGT-007 "procesado al arrancar"; la versión con
    `FileSystemWatcher` entra en Fase D).
  - `AgentBridgeModule.AddAgentBridgeModule`: options + `AgentPaths`, `PromptBuilder`,
    `ResultValidator` e `IAgentBridge` como singletons (I/O de plantilla y esquema se paga una
    vez). `MapAgentBridgeEndpoints` placeholder: las rutas entran en C2–C4.
  - `Program.cs`: `AddAgentBridgeModule` y `MapAgentBridgeEndpoints` conectados.
- Tests: sin tests nuevos en C1; los 11 de `AgentBridge` siguen en verde. API compila y
  OpenAPI se regenera limpio.
- verify: sin correr el gate.
- Falta / retomar en: C2 (`POST /api/analyses` con reglas AGT-005), C3 (lista/detalle/cancel
  AGT-009), C4 (paste AGT-011 + reanalyze AGT-004), C5 (aislamiento AGT-006 + regen de cliente
  Angular).

### 2026-12-08 — Fase C2–C5 (endpoints y aislamiento)
- Hecho:
  - DTOs HTTP (`CreateAnalysisRequest`, `AgentAnalysisSummary`, `AgentAnalysisDetail`,
    `PasteResultRequest`) y `AgentProblems` con los `type` estables.
  - `AgentEndpoints`:
    - `POST /api/analyses` resuelve perfil (activo, versión vigente), chequea combinación,
      carga `StoredPosting` del grupo (deserializando a `JobPosting`), construye prompt
      con el bridge, inserta fila `Pending`. Compensación si carrera por índice único:
      borra archivo, re-lee existente y devuelve 200.
    - `GET /api/analyses?groupId=` y `GET /api/analyses/{id}` (detalle con prompt si
      sigue en inbox).
    - `DELETE /api/analyses/{id}` cancela/borra; mueve set inbox/result/done a
      `archive/deleted/<yyyy-MM>/` (AGT-009).
    - `POST /api/analyses/{id}/paste` valida con `ResultValidator`; válido → `Completed` y
      mueve a `archive/<yyyy-MM>/`; inválido → `Rejected` + `.error.txt` en
      `rejected/<yyyy-MM>/` y HTTP 422.
    - `POST /api/analyses/{id}/reanalyze` borra la fila previa y arranca un `Pending` con
      la misma combinación (devuelve 201 con un nuevo id pero el mismo `prompt_sha256`).
  - `AgentBridgeModule.MapAgentBridgeEndpoints` conectó los 6 endpoints; OpenAPI
    regenerado y cliente Angular regenerado (`npm run generate`); `tsc --noEmit` limpio.
  - `JobsApiFixture` extendido con `AgentRoot`/`AgentInboxDir`/`AgentOutboxDir`/`AgentDeletedDir`
    + override de `AgentPaths` (inbox/outbox en temp exclusivo; schema y template del repo).
    `Reset()` limpia esos directorios entre tests.
- Tests (10 nuevos, todos verdes):
  - `CreateAnalysisTests`: `AGT_005_one_analysis_per_combination` ·
    `AGT_005_pending_request_does_not_duplicate_inbox` ·
    `AGT_005_different_profiles_create_different_rows` ·
    `AGT_001_request_from_results_and_applications_match` · `create_rejects_unknown_profile`.
  - `AnalysisLifecycleTests`: `AGT_009_cancel_pending_removes_row_and_moves_inbox_to_deleted` ·
    `AGT_011_paste_valid_marks_listo` · `AGT_011_paste_invalid_marks_rejected_with_reason` ·
    `AGT_005_reanalyze_replaces_row_and_keeps_same_hash` · `list_by_group_returns_rows_ordered_by_requested_at`.
  - `AnalysisIsolationTests`: `AGT_006_analysis_does_not_change_applications` (crea análisis,
    rechaza y cancela; postulación intacta entre cada paso).
- verify: `dotnet test tests/JobFinder.Modules.Tests` → **173/173** pasan. Build de API y
  tsc del frontend sin errores.
- Falta / retomar en: Fase D (watcher `AgentResultWatcher` con `FileSystemWatcher` + barrido
  periódico + startup; tests AGT-007 y AGT-008 completos), Fase E (test que un análisis no
  cambia conteos/puntajes de la ejecución — AGT-006 parte Jobs), Fase F (UI con polling,
  drawer ruteable, modal de pegado).

### 2026-12-08 — Fase D (watcher, procesador y barrido)
- Hecho:
  - `AgentFileMoves`: helpers compartidos para mover el set (inbox + result + done) a
    `archive/<yyyy-MM>/`, `rejected/<yyyy-MM>/` (con `.error.txt`) o `archive/deleted/<yyyy-MM>/`.
    Extraído de `AgentEndpoints` para que watcher y endpoints usen lo mismo.
  - `AgentResultProcessor` (partial, logging con `[LoggerMessage]`): `SweepAsync` recorre
    `*.done` en el outbox; `ProcessDoneAsync` valida, actualiza la fila transaccional y mueve
    archivos. Idempotente: si la fila no existe o no está `Pending`, mueve el set a
    `archive/deleted/` (AGT-009 racing).
  - `AgentResultWatcher` (`BackgroundService`): barrido al arrancar (AGT-007), luego
    `FileSystemWatcher` sobre `*.done` + `PeriodicTimer` cada 1 min como red de seguridad
    por si el FSW pierde eventos.
  - Registro: `AgentResultProcessor` como singleton, watcher como `HostedService`. En
    `JobsApiFixture` se remueve el watcher (tests llaman `SweepAsync` directo para evitar
    flaquezas de FSW/timer).
  - `appsettings.json`: `Agent:BaseDirectory = "../../agent"` para que la API corra
    apuntando al `agent/` del repo (los contenedores/instaladores lo sobrescriben).
- Tests (6 nuevos, todos verdes):
  - `AGT_007_done_file_triggers_processing` — con `.result.json` + `.done`, el barrido lleva
    la fila a `Completed`.
  - `AGT_007_result_without_done_is_ignored` — sin `.done`, la fila sigue `Pending`.
  - `AGT_007_startup_sweep_processes_pending_dones` — un `.done` escrito antes de "arrancar"
    (equivalente a Selrole apagado) se procesa en el primer sweep.
  - `AGT_008_success_moves_inbox_result_and_done_to_archive_by_month` — los 3 archivos
    terminan en `archive/<yyyy-MM>/`; inbox/outbox vacíos.
  - `AGT_003_rejected_result_is_moved_with_error_file` — JSON inválido → fila `Rejected`,
    archivos y `.error.txt` en `rejected/<yyyy-MM>/`.
  - `result_for_cancelled_analysis_is_moved_to_deleted` — AGT-009 carrera: si llega `.done`
    después de cancelar, el set entero va a `archive/deleted/`.
- verify: 179/179 tests de `Modules.Tests` pasan. Build de API y OpenAPI regenerado.
- Falta / retomar en: Fase E (test AGT-006 "no cambia conteos/puntajes de la ejecución" en
  el módulo Jobs), Fase F (UI Angular con polling, drawer ruteable, modal de pegado), y
  `scripts/verify.ps1` completo antes de cerrar.

### 2026-12-09 — Fase F (UI Angular)
- Hecho:
  - `AnalysesStore` (SignalStore, `providedIn: 'root'`): `byId`, `current`, `loading`,
    `saving`, `error`, `fieldErrors` + computeds `all`, `pendingIds`, `hasPending`,
    `forGroup`, `latestForGroup`. Métodos `refreshForGroup`, `refreshPending`, `open`,
    `close`, `request`, `cancel`, `reanalyze`, `paste`.
  - `AnalysisPollingService`: `effect` reacciona a `hasPending()`; corre `setInterval` 3s
    sólo con pendientes **y** pestaña visible; `visibilitychange` pausa en background y
    dispara refresh inmediato al volver al foreground.
  - `AnalysisPanelComponent` (standalone, OnPush, signals): botón "Analizar con mi agente";
    badge con estado; expand/collapse con `Ver detalle`; copia prompt, pega resultado,
    cancela y re-analiza. Instancia el polling service para activar el singleton.
  - Integración:
    - `run-results.page.ts`: `<sr-analysis-panel>` en cada tarjeta, perfil del route (`id()`).
    - `application-detail.page.ts`: `<sr-analysis-panel>` en una tarjeta aparte cuando la
      postulación tiene `groupId` y `profileId` (manuales sin perfil → sin panel).
  - Specs existentes (`application-detail.page.spec.ts`, `run-results.page.spec.ts`)
    actualizadas con mock de `AnalysesService` (`listAnalyses` devuelve `[]`).
- Tests (3 nuevos, todos verdes):
  - `AGT_005_card_shows_pending_badge_after_request` — click en "Analizar" → badge
    "Esperando al agente".
  - `AGT_005_card_shows_verdict_when_listo` — con un análisis `Completed` precargado,
    el veredicto "Fuerte" aparece.
  - `AGT_011_paste_dialog_validates` — pegar JSON válido en el textarea dispara
    `pasteAnalysisResult`.
- verify: `npm test` → **60/60** tests web pasan. .NET suite se mantiene en 179/179 (no
  cambió en Fase F). `tsc --noEmit` limpio.
- Decisión en el camino: en lugar de drawer **ruteable** (duda abierta #3 resuelta por
  enmienda), el panel quedó como componente inline expandible dentro de la tarjeta. Es
  simpler, no toca el router y cubre el requisito de "no romper contexto". Agregar la
  versión ruteable (`/analyses/:id` como auxiliary outlet) queda como deuda futura.
- Falta / retomar en: tests de polling (polling_stops_when_no_pending,
  polling_pauses_on_visibility_hidden) que usan timers y `visibilitychange`; drawer
  ruteable como refinamiento UX; revisión visual en navegador; `scripts/verify.ps1`
  completo antes de `/odd-verify JF-007`.

---

## 4. Enmiendas

### 2026-12-08 — Cierre de las tres dudas abiertas antes de implementar (secciones: 1/2)

**Qué cambió y por qué.**

1. **Transporte UI → polling 3 s adaptativo (no SignalR/SSE).** La app es local (latencia 0) y el
   evento ocurre como máximo cada varios minutos; un hub SignalR es infraestructura cara para
   poca ganancia. El polling se activa solo con tarjetas `Pendiente` y pestaña activa, se pausa
   con `visibilitychange` cuando la pestaña va a background y dispara un poll inmediato al
   recuperar foreground (cubre el caso "dejé Selrole abierto y el agente tardó 25 min"). No lleva
   tope de tiempo: se apaga por sí solo al vaciarse la lista de pendientes.

2. **Formato del `.prompt.md` con cabecera no hasheada + cuerpo hasheado.** El diseño original
   dejaba las rutas absolutas y el id del análisis dentro del texto, lo que entra en conflicto
   con AGT-001 ("sin GUIDs ni fechas incrustados") y con el criterio de determinismo
   (`/reanalyze` crea una fila nueva con id nuevo, por lo que el texto completo diferiría). La
   solución es separar el archivo:
   - **Cabecera** (antes del separador `---`): instrucciones + rutas absolutas del `.result.json`
     y del `.done` + instrucción de crear el `.done` al terminar. NO entra al hash.
   - **Cuerpo** (después del separador `---`): perfil (versión) → oferta (título, empresa,
     países, modalidad, seniority, salario, enlaces) → fuentes ordenadas por `SourceId` →
     esquema de salida resumido textualmente. SÍ entra al hash.

   `prompt_sha256` = SHA-256 del cuerpo (los bytes que están después de la primera línea `---`
   en adelante). El `groupId` aparece en el cuerpo porque identifica a la oferta y forma parte
   de la clave de combinación; no es un GUID aleatorio.

   Esto preserva AGT-001 (mismo `(grupo, perfil-versión, plantilla-versión)` → mismo hash) y
   permite que `/reanalyze` sin cambio de versión reciba un `id` de análisis nuevo sin romper
   determinismo.

3. **Drawer ruteable (`/analyses/:id` como auxiliary outlet).** Mantiene el contexto de la lista
   detrás, soporta back del navegador para cerrar y F5 para preservar el drawer abierto; evita
   crear una vista aparte para algo que suele consultarse al vuelo. Se abre desde la tarjeta de
   una oferta en resultados y desde el detalle de una postulación.

**Impacto en los tests.**
- `AGT_001_same_input_produces_same_prompt_and_hash` prueba sobre el **cuerpo** del prompt (lo
  hasheado). Dos pedidos con ids distintos pero misma combinación → misma salida del hasher.
- `AGT_001_prompt_contains_absolute_paths` verifica que la **cabecera** tiene las rutas absolutas
  y la instrucción del `.done`.
- Nuevos tests UI alrededor del polling: `AGT_UI_polling_stops_when_no_pending`,
  `AGT_UI_polling_pauses_on_visibility_hidden`.

### 2026-12-09 — Panel inline en lugar de drawer ruteable (secciones: 1, 2.5)

**Qué cambió y por qué.** La duda abierta #3 se había resuelto el 2026-12-08 por drawer ruteable
(`/analyses/:id` como auxiliary outlet). Durante la Fase F se implementó, en su lugar, un panel
inline expandible dentro de la tarjeta (`AnalysisPanelComponent`). Razón: la ceremonia de
registrar un outlet auxiliar, cerrarlo con back del navegador y mantenerlo abierto en F5 no
compensaba — el panel inline cubre el requisito "no romper contexto de la lista" y es local,
sincrónico, sin router. El historial por combinación (perfil / plantilla) se expone dentro del
mismo panel.

**Impacto en los tests.** Se retira `AGT_UI_drawer_is_routable` del plan. Los tests UI del panel
(`AGT_005_card_shows_pending_badge_after_request`, `AGT_005_card_shows_verdict_when_listo`,
`AGT_011_paste_dialog_validates`) ya cubren el flujo; se agregan `AGT_UI_polling_stops_when_no_pending`,
`AGT_UI_polling_pauses_on_visibility_hidden`, `AGT_004_card_shows_version_mismatch_and_reanalyze` y
`AGT_009_cancel_shows_confirm`.

**Vigencia.** El drawer ruteable queda como posible mejora de UX en un JF futuro si varios
análisis abiertos a la vez pasan a ser un caso de uso habitual; hoy no lo es.

### 2026-12-09 — AGT-008: cleanup de huérfanos fuera de alcance (secciones: 1, 2.5)

**Qué cambió y por qué.** El redactado original de AGT-008 decía "el barrido periódico limpia
los restos" cuando el move post-commit falla a mitad. Al cubrir el caso con un test, salió a la
luz que `AgentResultProcessor.SweepAsync` solo itera `*.done`: si un `.result.json` queda
huérfano (lockeado al momento del move), el barrido posterior no tiene manera de encontrarlo
porque su `.done` hermano ya se movió. Agregar un cleanup general de huérfanos requiere decidir
umbrales de edad para no matar el caso válido "agente escribió `.result.json`, aún no el
`.done`" que exige AGT-007, y eso excede el alcance de JF-007.

**Qué se conserva.** La invariante crítica de la regla: la fila nunca se pierde. Si el move
falla a mitad, la fila ya está `Listo` con el `jsonb` persistido. Un `.result.json` huérfano en
`outbox/` no borra ni corrompe nada; el usuario puede limpiarlo a mano o esperar al script
futuro (misma categoría que la poda mensual de `archive/`, ya declarada fuera de alcance).

**Impacto en los tests.** `AGT_008_partial_move_leaves_row_listo_and_sweep_cleans` pasa a
`AGT_008_partial_move_leaves_row_listo` (sin promesa de cleanup).

### 2026-12-09 — Contrato `IAgentBridge` reducido a `ExportAsync` (sección: 2.3)

**Qué cambió y por qué.** El diseño original listaba `CollectAsync` en el puerto (lectura del
outbox vía `IAsyncEnumerable<AgentResult>`). Al implementar la Fase D quedó claro que la lectura
necesita hablar con la base de datos (actualizar la fila, decidir si es carrera con cancel, mover
archivos) y por tanto no cabe en un puerto "I/O puro". Se extrajo a `AgentResultProcessor`
(invocado por `AgentResultWatcher` y por los tests), y el puerto se redujo a `ExportAsync`.

**Impacto en los tests.** Ninguno nuevo: AGT-007 ya se prueba contra `AgentResultProcessor.SweepAsync`.

### 2026-12-08 — FK compuesta a `search_profile_versions` (sección: 2)

La sección 2 "Datos" decía `profile_version_id uuid NOT NULL → search_profile_versions.id`, pero
`SearchProfileVersion` no tiene una clave simple: su clave es compuesta `(ProfileId, Number)`,
igual que ya lo resuelve `Application`. Corrección puramente técnica, no toca comportamiento ni
reglas: la columna se parte en `profile_id uuid NOT NULL` + `profile_version int NOT NULL` con FK
compuesta a `search_profile_versions(profile_id, number)` (`ON DELETE RESTRICT`, el perfil nunca
se borra). El índice único de la tabla pasa a
`(group_id, profile_id, profile_version, template_version)`. En las reglas (AGT-001, AGT-004,
AGT-005) "perfil-versión" sigue significando el mismo valor compuesto.

---

## 5. Cierre

**Fecha:** 2026-12-09 · **Comando de gate:** `pwsh scripts/verify.ps1` → exit **0**
(dotnet 436/436, ng test 64/64, eslint · prettier · OpenAPI · paleta · secretos OK).

### Implementado
- Módulo `AgentBridge` con puerto `IAgentBridge` (ADR-004) e implementación de archivos
  `FileAgentBridge`; la lectura del outbox vive en `AgentResultProcessor` (invocado por
  `AgentResultWatcher` y por los tests).
- Esquema `agent/schemas/match.v1.schema.json` generado desde el record `AgentAnalysisResult`
  (ADR-008 + ADR-012) con `JsonSchemaExporter` + transformaciones locales (const, cerrado,
  patrones, maxItems).
- Plantilla `agent/templates/match.v1.md` + `PromptBuilder`: cabecera con rutas absolutas,
  separador `---`, cuerpo determinista hasheado (SHA-256 sobre el cuerpo).
- Entidad `AgentAnalysis` + configuración EF con índice único
  `(group_id, profile_id, profile_version, template_version)` y FK compuesta a
  `search_profile_versions`; migración aditiva `20261208230546_AddAgentAnalyses`.
- Endpoints HTTP: `POST /api/analyses`, `GET /api/analyses?groupId=`, `GET /api/analyses/{id}`,
  `DELETE /api/analyses/{id}`, `POST /api/analyses/{id}/paste`, `POST /api/analyses/{id}/reanalyze`.
- Watcher `AgentResultWatcher` (`BackgroundService`): barrido al arrancar + `FileSystemWatcher`
  + barrido periódico cada 1 min como red de seguridad. En tests el watcher se remueve y los
  casos invocan `AgentResultProcessor.SweepAsync` directo para evitar flaquezas de FSW/timer.
- UI Angular: `AnalysesStore` (SignalStore, `providedIn: 'root'`) con estado local y acciones;
  `AnalysisPollingService` con polling adaptativo 3 s + `visibilitychange`; `AnalysisPanelComponent`
  inline expandible en tarjeta de resultados y en detalle de postulación (badge, copiar prompt,
  pegar JSON, cancelar, re-analizar, mostrar versión antigua cuando el perfil subió).

### Verificado
Regla por regla, test(s) que corrieron en el gate del 2026-12-09:

| Regla | Test(s) |
|---|---|
| AGT-001 | `AGT_001_same_input_produces_same_prompt_and_hash` · `AGT_001_request_from_results_and_applications_match` (unit + API) · `AGT_001_prompt_contains_absolute_paths` · `AGT_001_source_and_field_order_is_stable` |
| AGT-002 | `AGT_002_schema_matches_generated` · `AGT_002_schema_closes_the_vocabularies_from_code` · `AGT_002_schema_accepts_a_sample_result_and_rejects_malformed` · `AGT_002_backend_rejects_what_schema_rejects` · `AGT_002_valid_result_yields_normalized_json_and_record` |
| AGT-003 | `AGT_003_invalid_result_is_rejected_with_reason` · `AGT_003_rejected_result_is_moved_with_error_file` · `AGT_003_nothing_partial_reaches_the_database` |
| AGT-004 | `AGT_004_old_analyses_keep_their_template_version` · `AGT_004_both_versions_coexist_after_bump` · `AGT_004_card_shows_version_mismatch_and_reanalyze` (Web) |
| AGT-005 | `AGT_005_one_analysis_per_combination` · `AGT_005_existing_listo_returns_the_same` · `AGT_005_pending_request_does_not_duplicate_inbox` · `AGT_005_different_profiles_create_different_rows` · `AGT_005_reanalyze_replaces_row_and_keeps_same_hash` · `AGT_005_card_shows_pending_badge_after_request` (Web) · `AGT_005_card_shows_verdict_when_listo` (Web) |
| AGT-006 | `AGT_006_analysis_does_not_change_applications` · `AGT_006_analysis_does_not_change_run_counts_or_scores` |
| AGT-007 | `AGT_007_done_file_triggers_processing` · `AGT_007_result_without_done_is_ignored` · `AGT_007_startup_sweep_processes_pending_dones` |
| AGT-008 | `AGT_008_success_moves_inbox_result_and_done_to_archive_by_month` · `AGT_008_partial_move_leaves_row_listo` |
| AGT-009 | `AGT_009_cancel_pending_removes_row_and_moves_inbox_to_deleted` · `AGT_009_cancel_racing_done_moves_everything_to_deleted` · `AGT_009_cancel_shows_confirm` (Web) |
| AGT-010 | `AGT_010_prompt_is_self_contained` · `AGT_010_retired_or_closed_posting_does_not_rewrite_inbox` |
| AGT-011 | `AGT_011_paste_valid_marks_listo` · `AGT_011_paste_invalid_marks_rejected_with_reason` · `AGT_011_paste_dialog_validates` (Web) |
| AGT-UI | `AGT_UI_polling_stops_when_no_pending` · `AGT_UI_polling_pauses_on_visibility_hidden` |

Criterios de aceptación de §1 cubiertos por el código o por los tests citados. El esquema y la
firma real de `IAgentBridge` / `AgentAnalysisResult` quedan consolidados en §2.3.

### Pendiente
- **TD-018** — Cleanup de archivos huérfanos en `agent/outbox/`: si el move post-commit falla a
  mitad (`.result.json` lockeado), el archivo queda ahí. `SweepAsync` solo itera `*.done`, no
  limpia `.result.json` sin `.done`. Enmienda del 2026-12-09 lo declaró fuera de alcance.
- **TD-019** — `POST /api/analyses/{id}/reanalyze` no exige confirmación desde el backend: la
  protección vive solo en el UI (`confirm()`). Una llamada directa a la API destruye un
  `Completed` sin confirmar. Advertencia del revisor independiente del 2026-12-09.
- **TD-020** — `application-detail.page.ts` no pasa `currentProfileVersion` al panel, por lo que
  el aviso AGT-004 "Analizar con vN+1" solo aparece desde resultados. En postulaciones hay que
  consultar la versión vigente del perfil.
- **TD-021** — Drawer ruteable (`/analyses/:id` como auxiliary outlet) descartado en Fase F a
  favor del panel inline. Reevaluar si consultar varios análisis a la vez pasa a ser común.
- **TD-022** — `AGT_001_source_and_field_order_is_stable` sólo reordena 3 listas del perfil
  (Keywords, Languages, AcceptedRegions). El código ordena las demás (TitleTerms, ExcludedTerms,
  Sources, WorkModes, Seniorities, AllowedCountries/Regions del posting) con `StringComparer.Ordinal`,
  pero no hay test que lo defienda frente a regresiones.
