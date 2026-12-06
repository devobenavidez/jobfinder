# JF-002 — Contrato de fuentes

- **Nivel:** Contrato — se entiende sin investigar (con tres decisiones de diseño), pero crea el contrato del que dependen todas las fuentes (JF-003, JF-008) y la búsqueda (JF-005), y declara los términos de uso de cada fuente; no se retoma solo con el diff.
- **Estado:** Cerrado
- **Fecha:** 2026-12-06
- **Módulos:** Sources (Sources.Abstractions, Sources, Sources.ContractTests)
- **ADRs:** ADR-007; aplica ADR-002

---

## 1. Qué se pidió

### Problema
No hay forma de conectar fuentes de empleo, y cada una entrega sus datos con forma, calidad y
condiciones de uso distintas.

### Comportamiento esperado
- El resto del sistema recibe las ofertas de **cualquier fuente con la misma forma**, sin saber de
  dónde vienen.
- Agregar una fuente nueva es **poco trabajo**: una clase que traduce la respuesta de la API, un
  fixture grabado y una clase de test que hereda la suite. Nada más del sistema se toca.
- La suite de contrato **detecta los errores de una fuente antes de usarla**: URL para aplicar
  inválida, HTML en la descripción, países mal codificados, respuestas vacías o rotas.
- Los **términos de uso** de cada fuente (límite de llamadas, atribución) quedan **declarados en su
  código** y la infraestructura los hace cumplir.
- Lo que una fuente no dice queda **vacío, nunca supuesto**; decidir si se puede postular es de la
  búsqueda (JF-005).

### Reglas
- **SRC-001** — Lo que la fuente no dice queda vacío o desconocido, nunca supuesto: países,
  regiones, salario, seniority y modalidad (`Unknown`).
- **SRC-002** — La URL para aplicar es absoluta y `https`. Si la fuente da el formulario directo
  del ATS y también su propia página, la URL para aplicar es la del ATS y la otra queda como URL de
  detalle.
- **SRC-003** — Toda oferta trae título, empresa e identificador externo no vacíos, y el
  identificador no se repite dentro de una misma respuesta.
- **SRC-004** — Los países van como códigos ISO 3166-1 alfa-2 (`CO`) y las regiones salen de una
  lista cerrada (`LATAM`, `AMERICAS`, `EUROPE`, `WORLDWIDE`…).
- **SRC-005** — La descripción llega como texto plano, sin HTML. La limpieza la hace la clase base,
  no cada fuente.
- **SRC-006** — Una respuesta vacía devuelve cero ofertas, sin error. Una respuesta rota da un error
  claro de "respuesta inválida de la fuente X" (`SourceResponseException`), nunca un error genérico.
- **SRC-007** — Una búsqueda cancelada se detiene sin seguir llamando a la fuente.
- **SRC-008** — Una oferta individual inválida (por ejemplo, sin URL para aplicar) se descarta y
  queda registrada en el log, sin tumbar el resto de la respuesta.
- **SRC-009** — Cada fuente declara un identificador estable, su límite de llamadas y la atribución
  cuando sus términos la exigen, y eso coincide con `docs/sources.md`.
- **SRC-010** — Nunca se hace una llamada que supere el límite de una fuente: se corta y se informa
  "límite alcanzado", sin esperar ni reintentar.
- **SRC-011** — Las llamadas salen con un `User-Agent` genérico de JobFinder, sin datos personales.
- **SRC-012** — Una fuente nueva queda disponible con solo existir en el proyecto de fuentes; no se
  registra en una lista a mano.

### Criterios de aceptación
- [ ] `Sources.Abstractions` contiene el contrato de `docs/architecture.md` §2 y sigue sin
      referencias a otros proyectos (test de arquitectura de JF-001).
- [ ] Existen `JsonApiSource<TResponse>` y `AtsSource<TSettings>`: una fuente nueva solo implementa
      "armar la petición" y "traducir la respuesta".
- [ ] `JobSourceContractTests<TSource>` cubre las 7 comprobaciones de §2, cada test con el ID de su
      regla.
- [ ] Una fuente JSON de prueba y una ATS de prueba (solo en tests), con fixtures, heredan la suite y
      la pasan; al romper un fixture a propósito, la suite falla por la regla correcta.
- [ ] Las fuentes se registran solas (test).
- [ ] Límite de llamadas y reintentos por fuente; un test prueba que se corta al llegar al límite.
- [ ] Configuración tipada con `ValidateOnStart` (diferido de JF-001).
- [ ] `verify` → exit 0 y `ContractTests` deja de dar exit 8.
- [ ] ADR-007 registra el contrato.

### Fuera de alcance
- Fuentes reales: Himalayas, Get on Board, etc. (JF-003) y ATS (JF-008).
- Caché de respuestas y persistencia de ofertas.
- **Contador de límite de llamadas persistente:** en JF-002 vive en memoria; JF-005 lo guarda en
  Postgres y no se cierra sin eso (decisión del usuario, 2026-12-06: hasta JF-005 nada dispara
  búsquedas reales; JF-003 solo hace la llamada única que graba el fixture).
- Elegibilidad por país, puntaje y deduplicación entre fuentes (JF-005).
- UI y endpoints nuevos.
- Formulario de settings por fuente (el contrato trae `SettingsType`; el formulario es de JF-004).

### Dudas abiertas
—

---

## 2. Diseño

### Enfoque
`Sources.Abstractions` queda como **contrato puro**: records, enums, el vocabulario de regiones,
la lista ISO de países y las excepciones tipadas; sin paquetes ni referencias, para que `Modules`
dependa solo de eso. Todo lo que hace trabajo va en `JobFinder.Sources`:
- **Clases base:** son el único lugar que hace HTTP, deserializa, limpia HTML y valida cada oferta
  antes de entregarla. Cada adaptador implementa `BuildRequest` y `Map`.
- **Infraestructura:** registro por escaneo, cliente HTTP con resiliencia, limitador y `User-Agent`.

Las ofertas inválidas se descartan en la clase base (SRC-008), así un adaptador con un dato malo no
rompe la búsqueda. La suite comprueba que con fixtures reales no se descarte nada indebido.

### Decisiones (van al ADR-007)
1. **Probar sin fuentes reales:** `FakeBoardSource : JsonApiSource<…>` y
   `FakeAtsSource : AtsSource<…>` viven solo en `JobFinder.Sources.ContractTests`, con fixtures en
   `Fixtures/fake-board/` y `Fixtures/fake-ats/`, y heredan la suite como lo hará cada fuente real.
2. **HTML → texto con AngleSharp 1.11.0 (MIT):** parser HTML5 conforme a la especificación. Un
   recorrido propio convierte bloques (`p`, `li`, `br`, `h*`) en saltos de línea, decodifica
   entidades y colapsa espacios. Se descartan:
   - regex, que rompe con HTML real;
   - HtmlAgilityPack, que no sigue el algoritmo HTML5 y con el que hay que escribir el mismo
     recorrido igual.
3. **Infraestructura incluida:** registro automático, resiliencia, limitador en memoria y
   `User-Agent`. El caché queda fuera (JF-005).

### Piezas
- **`Sources.Abstractions`:**
  - `IJobSource`, `SourceDescriptor`, `SourceQuery`, `JobPosting` (como en §2);
  - `SourceCapabilities` (Flags), `WorkMode`, `Seniority`, `SalaryRange`;
  - `RateLimitPolicy(int Permits, TimeSpan Window)`, `Attribution(string Text, Uri Url)`;
  - `Regions` (vocabulario cerrado + `IsKnown`), `CountryCodes` (lista ISO 3166-1 alfa-2 +
    `IsValid`);
  - `SourceResponseException(sourceId, …)`, `SourceRateLimitedException(sourceId, retryAfter)`.
- **`Sources`:**
  - `JsonApiSource<TResponse>`, `AtsSource<TSettings>` (`TSettings : IHasCompanyBoards`);
  - `HtmlText.ToPlainText`, `JobPostingValidator`;
  - `AddJobSources(params Assembly[])`, `SourcesOptions`, `SourceRateLimiter`, `RateLimitHandler`.
- **Cliente HTTP:**
  - un solo cliente con nombre, `job-sources`, con `AddStandardResilienceHandler`: reintentos que
    respetan `Retry-After` y timeouts;
  - la clase base marca cada petición con el id de la fuente (`HttpRequestMessage.Options`);
  - `RateLimitHandler` va **dentro** del handler de resiliencia, así **cada intento cuenta** contra
    el límite.
- **Limitador:**
  - ventana fija por fuente, en memoria, con `TimeProvider`;
  - sin cupo lanza `SourceRateLimitedException`; esa excepción no es transitoria, así que la
    resiliencia no la reintenta (SRC-010).
- **`SourcesOptions`** (sección `Sources`):
  - `UserAgent` obligatorio, por defecto `JobFinder/0.1` (corregido por la enmienda del 2026-12-06,
    *Correcciones de la verificación*);
  - validado al arrancar con `ValidateOnStart`: no vacío y sin `@` (SRC-011);
  - registrado vía `AddJobSources` desde `Program.cs`.
- **Catálogo (SRC-009):** un test recorre los `IJobSource` concretos de `JobFinder.Sources` y exige
  que su `Id` esté en la tabla de `docs/sources.md`. Hoy no hay ninguno; aplica desde JF-003. Las
  fuentes de prueba no cuentan.

### Paquetes nuevos (versión exacta en `Directory.Packages.props`)
| Paquete | Versión | Uso |
|---|---|---|
| AngleSharp | 1.11.0 | HTML → texto (Sources) |
| Microsoft.Extensions.TimeProvider.Testing | 10.11.1 | `FakeTimeProvider` (tests) |
| Microsoft.Extensions.Diagnostics.Testing | 10.11.x (se fija al construir) | `FakeLogger` para SRC-008 (tests) |

### Superficie
Sin endpoints nuevos.

### Datos
Sin cambios en la base de datos ni migraciones.

### Plan de tests
Todo en `tests/JobFinder.Sources.ContractTests`.
- **Suite:** `Contract/` (la base abstracta). Se ejecuta para `FakeBoardSource` y `FakeAtsSource`.
- **Infraestructura:** `Infrastructure/`.

| Regla / criterio | Test |
|---|---|
| SRC-001 | `SRC_001_unknown_fields_stay_empty` (fixture con oferta sin ubicación ni salario) |
| SRC-002 | `SRC_002_apply_url_is_absolute_https` (suite) · `SRC_002_direct_ats_url_wins_over_board_page` |
| SRC-003 | `SRC_003_required_fields_present_and_external_id_unique` (suite) |
| SRC-004 | `SRC_004_countries_are_iso_alpha2_and_regions_in_vocabulary` (suite) |
| SRC-005 | `SRC_005_description_has_no_html` (suite) · `SRC_005_html_to_text_keeps_paragraphs_and_decodes_entities` |
| SRC-006 | `SRC_006_empty_response_yields_no_postings` · `SRC_006_malformed_response_throws_source_response_exception` (suite) |
| SRC-007 | `SRC_007_cancellation_stops_enumeration` (suite) |
| SRC-008 | `SRC_008_invalid_posting_is_discarded_and_logged` · `SRC_008_duplicate_external_id_keeps_first` |
| SRC-009 | `SRC_009_descriptor_is_valid` (suite) · `SRC_009_every_source_is_in_catalog` |
| SRC-010 | `SRC_010_call_beyond_limit_is_rejected_without_waiting` · `SRC_010_each_retry_attempt_counts` · `SRC_010_window_resets_after_period` |
| SRC-011 | `SRC_011_requests_use_generic_user_agent` · `SRC_011_user_agent_with_personal_data_fails_on_start` |
| SRC-012 | `SRC_012_sources_are_registered_by_assembly_scan` |
| Abstractions sin referencias | `Architecture_sources_abstractions_has_no_project_references` (existente) |
| Suite detecta fixture roto | manual: romper un fixture → falla el test de la regla correcta (se registra en la bitácora) |

### Riesgos
- **ADR-007 (registrado):** fija el contrato (`IJobSource` y records), las tres decisiones de
  arriba y que la validación de ofertas vive en la clase base.
- **AngleSharp 1.11.0 salió el 2026-11-24:** si aparece un bug, se fija la 1.10.x.
- **El limitador en memoria se reinicia con la API:** aceptado hasta JF-005 (*Fuera de alcance*).
- **Un solo cliente HTTP para todas las fuentes** comparte timeouts. Si una fuente necesita otros,
  se pasa a clientes por fuente sin tocar el contrato.
- **`SettingsType` como `Type?`** acopla el contrato a reflexión. Se revisa en JF-004 cuando el
  wizard lo use; cambiarlo sería una enmienda de nivel Contrato.

---

## 3. Bitácora de construcción

### 2026-12-06
- Hecho:
  - **`Sources.Abstractions`** (sin paquetes):
    - `IJobSource`, `SourceDescriptor`, `SourceQuery`, `JobPosting`;
    - enums, `SalaryRange`, `RateLimitPolicy`, `Attribution`;
    - `Regions` (7 regiones), `CountryCodes` (249 códigos ISO), `SourceResponseException`,
      `SourceRateLimitedException`.
  - **`Sources`:**
    - `JobSourceBase`, `JsonApiSource<TResponse>`, `AtsSource<TSettings, TResponse>`;
    - `HtmlText` (AngleSharp), `ApplyLinks`, `JobPostingValidator`;
    - `SourceRateLimiter` + `RateLimitHandler` (dentro de la resiliencia), `SourcesOptions`
      (`ValidateOnStart`), `AddJobSources` (escaneo + cliente `job-sources`).
  - **API:** `Program.cs` registra `AddJobSources`.
  - **Tests:**
    - `FakeBoardSource` / `FakeAtsSource` con fixtures, suite `JobSourceContractTests<T>`;
    - `SourceTestHost`, que usa el registro real con handler, reloj y logger falsos.
  - **Paquetes:** AngleSharp 1.11.0, TimeProvider.Testing y Diagnostics.Testing 10.11.1; lockfiles
    actualizados.
  - **Arreglo en `verify.ps1`:** `Invoke-Step` devolvía la salida del comando junto con `$true/$false`,
    así que un restore fallido se tomaba como éxito y los tests corrían sobre el build anterior.
    Ahora la salida va a `Out-Host`; probado con lockfiles desactualizados: el restore falla y ya no
    corre build ni tests.
- Tests: 43 en `ContractTests` (suite × 2 fuentes + infraestructura) — pasan. Total del gate: 48 de
  backend + 3 de frontend.
- RED (mutaciones, cada una revertida después):

  | Mutación | Falla |
  |---|---|
  | Sin `HtmlText` | `SRC_005_description_has_no_html` (ambas fuentes) |
  | Limitador fuera de la resiliencia | `SRC_010_each_retry_attempt_counts` |
  | `UserAgent` sin chequeo de `@` | `SRC_011_user_agent_with_personal_data_fails_on_start` |
  | Sin deduplicar | `SRC_008_duplicate_external_id_keeps_first` |
  | `Map` sin envolver excepciones | `SRC_006_unexpected_shape_throws_source_response_exception` |
  | **Fixture roto** (apply `http`) | `SRC_008_valid_fixture_loses_no_postings` (criterio de aceptación) |
- verify: `pwsh scripts/verify.ps1` → exit 0 (sin la nota de exit 8).
- Falta / retomar en: el usuario acepta las enmiendas del 2026-12-06; después `/odd-verify JF-002`
  (Contrato: con revisión independiente).

### 2026-12-06 (correcciones de `/odd-verify`)
- Hecho: los 2 bloqueantes, las 5 advertencias y las sugerencias de la revisión independiente
  (detalle en la enmienda *Correcciones de la verificación*):
  - `JobSourceBase` traduce toda falla a `SourceResponseException` (`Translate`) y descarta ofertas
    `null` o que no se pueden normalizar;
  - `User-Agent` por defecto `JobFinder/0.1`; `RateLimitHandler` lo impone y rechaza peticiones sin
    fuente;
  - `ApplyLinks` prefiere `https`; un circuito por dominio; `HtmlText` reconoce HTML escapado y
    respeta texto plano con `<…>`; tableros ATS sin vacíos ni repetidos;
  - validador: salario, moneda, fecha de publicación, entidades en título y empresa;
    `SourceDependencies` suma `TimeProvider`;
  - suite: SRC-002/003/004 miran la salida del adaptador antes de la validación;
  - `CountryCodes.cs` pasado de Windows-1252 a UTF-8; `docs/architecture.md` §2 actualizado.
- Tests: 75 en `ContractTests` — pasan. RED previo: los 26 casos nuevos de comportamiento fallaban
  antes de corregir (compilando con stubs). Nuevos:
  - `FailureTranslationTests`: `SRC_006_attempt_timeout_…`, `SRC_006_http_client_timeout_…`,
    `SRC_006_unreadable_body_…`, `SRC_006_unexpected_error_…`, `SRC_006_invalid_ats_settings_…`,
    `SRC_006_open_circuit_is_reported_and_isolated_per_host`, `SRC_008_null_posting_is_discarded_and_logged`;
  - `FakeAtsBehaviorTests`: `SRC_007_cancellation_skips_remaining_boards`,
    `SRC_010_repeated_or_empty_boards_are_requested_once`;
  - `JobPostingValidatorTests`: `SRC_001_inconsistent_salary_is_unknown`,
    `SRC_001_currency_is_iso_code_or_unknown`, `SRC_001_consistent_salary_is_kept`,
    `SRC_001_implausible_published_at_is_unknown`, `SRC_001_plausible_published_at_is_kept`,
    `SRC_003_title_and_company_entities_are_decoded`, `SRC_003_title_made_only_of_entities_and_spaces_is_rejected`;
  - `SRC_002_https_board_page_wins_over_http_direct_ats`, `SRC_005_double_escaped_html_is_converted`,
    casos nuevos en `SRC_005_plain_or_empty_input_is_preserved`;
  - `SRC_011_adapter_cannot_override_user_agent`, `SRC_010_request_without_source_is_rejected`,
    `SRC_010_sources_cannot_receive_their_own_http_client`, `SRC_009_source_ids_are_unique`.
- RED por mutación: sin `SelectPipelineByAuthority` → falla `SRC_006_open_circuit_is_reported_and_isolated_per_host`;
  sin quitar el `User-Agent` del adaptador → falla `SRC_011_adapter_cannot_override_user_agent`.
- verify: `pwsh scripts/verify.ps1` → exit 0 (80 tests de backend + 3 de frontend).
- Falta / retomar en: `/odd-verify JF-002`.

### 2026-12-06 (segunda verificación)
- Hecho: las 4 advertencias de la segunda revisión, el `429` y las etiquetas en título y empresa
  (enmienda *Segunda verificación*):
  - `HtmlText`: detecta HTML solo con etiquetas reconocibles; dentro del HTML, un `<` que no abre una
    etiqueta conocida es texto; repite la conversión hasta 3 pasadas (HTML mezclado con escapado);
    separa celdas `td`/`th`. `ToInlineText` quita etiquetas;
  - `SourcesOptions`: el `User-Agent` tampoco admite `://` ni `www.`;
  - validador: enums que no existen → `Unknown`/`null`;
  - `429` → `SourceRateLimitedException` con el `Retry-After` de la fuente (o la ventana declarada),
    sin reintentos;
  - la suite reconoce HTML por etiquetas conocidas, así un `List<string>` legítimo no la hace fallar.
- Tests nuevos: `SRC_005_mixed_real_and_escaped_html_leaves_no_tags`,
  `SRC_005_angle_brackets_inside_html_are_kept_as_text`, `SRC_005_table_cells_are_separated`, caso
  `a<b and c>d` en `SRC_005_plain_or_empty_input_is_preserved`, casos con URL en
  `SRC_011_user_agent_with_personal_data_fails_on_start`, `SRC_001_undefined_enum_values_are_unknown`,
  `SRC_001_defined_enum_values_are_kept`, `SRC_003_title_and_company_lose_html_tags`,
  `SRC_010_source_429_is_reported_as_limit_without_retrying`,
  `SRC_010_source_429_without_retry_after_uses_declared_window` — 86 en `ContractTests`, pasan.
- RED: antes del arreglo, el test del `429` con `Retry-After: 120` quedó esperando (la resiliencia
  reintentaba respetando la espera) y se cortó. Mutaciones, cada una revertida: una sola pasada →
  fallan `SRC_005_mixed_…`, `SRC_005_double_escaped_…` y `SRC_003_title_and_company_lose_html_tags`;
  sin proteger `<` → `SRC_005_angle_brackets_…`; sin separar celdas → `SRC_005_table_cells_…`; sin
  chequeo de `://` → `SRC_011_user_agent_with_personal_data_fails_on_start`; sin chequeo de enum →
  `SRC_001_undefined_enum_values_are_unknown`.
- verify: `pwsh scripts/verify.ps1` → exit 0 (91 tests de backend + 3 de frontend).
- Falta / retomar en: `/odd-verify JF-002`.

### 2026-12-06 (tercera verificación)
- Hecho (enmienda *Tercera verificación*): `HtmlText` sin varias pasadas, lo escapado es contenido,
  más etiquetas reconocidas (Word, `<?xml`, `iframe`…), entidades sobrantes decodificadas;
  `SourceRateLimiter.BlockUntil` + `RateLimitHandler` bloquean la fuente tras un `429`; el circuito no
  cuenta `429`; `SourceRequest.RetryAfter` compartido; `User-Agent` solo con tokens de producto;
  ADR-007 y `docs/architecture.md` §2 actualizados.
- Tests nuevos: `SRC_005_escaped_tag_mentions_are_kept` (4 casos), `SRC_005_word_and_unlisted_tags_are_removed`,
  `SRC_005_double_escaped_entities_inside_html_are_decoded`, `SRC_003_escaped_tag_mention_in_title_is_kept`,
  `SRC_010_source_429_blocks_the_source_until_retry_after`, `SRC_010_source_429_with_retry_after_date_is_honored`,
  `SRC_010_source_429_with_past_retry_after_date_uses_declared_window`, `SRC_010_source_429_does_not_open_the_circuit`,
  `SRC_011_generic_product_tokens_are_valid`, casos de dominio en
  `SRC_011_user_agent_with_personal_data_fails_on_start`. Cambian de expectativa (por la decisión):
  `SRC_005_escaped_markup_inside_real_html_is_content` (antes `…_leaves_no_tags`) y
  `SRC_003_title_and_company_lose_html_tags`. 103 en `ContractTests`, pasan.
- RED: 14 fallaban antes del arreglo. Mutaciones (cada una revertida): sin `ShouldHandle` del
  circuito → `SRC_010_source_429_does_not_open_the_circuit`; sin `BlockUntil` →
  `SRC_010_source_429_blocks_the_source_until_retry_after`; scripts sin escapar en lo decodificado →
  `SRC_005_escaped_tag_mentions_are_kept` y `SRC_003_escaped_tag_mention_in_title_is_kept`; sin
  prefijos ni `<?` → `SRC_005_word_and_unlisted_tags_are_removed`; sin decodificar entidades
  sobrantes → `SRC_005_double_escaped_entities_inside_html_are_decoded`; validación anterior del
  `User-Agent` → `SRC_011_user_agent_with_personal_data_fails_on_start`.
- verify: `pwsh scripts/verify.ps1` → exit 0 (108 tests de backend + 3 de frontend).
- Falta / retomar en: `/odd-verify JF-002`.

### 2026-12-06 (cuarta verificación)
- Hecho (enmienda *Cuarta verificación*): `Markup.Remains` en la suite; `Timeout` en los 6 tests del
  `429`; regex del `User-Agent` con `\z` y versión numérica; `HtmlText` normaliza tras decodificar,
  protege `script` sin cierre y reconoce etiquetas raras y personalizadas.
- Tests nuevos: `SRC_005_suite_accepts_tag_mentions`, `SRC_005_suite_rejects_leftover_markup`,
  `SRC_005_double_escaped_spaces_are_collapsed`, `SRC_005_unclosed_script_mention_in_html_keeps_the_rest`,
  `SRC_005_closed_script_is_still_removed`, `SRC_005_rare_and_custom_tags_are_removed`, dos casos más en
  `SRC_011_user_agent_with_personal_data_fails_on_start`. 116 en `ContractTests`, pasan.
- RED: 5 fallaban antes del arreglo. Mutaciones (revertidas): sin el `ShouldHandle` del reintento →
  3 tests del `429` fallan por timeout a los 15 s; sin proteger `script` sin cierre, sin normalizar
  tras decodificar y sin elementos personalizados → falla el test de cada caso.
- verify: `pwsh scripts/verify.ps1` → exit 0 (121 tests de backend + 3 de frontend).
- Falta / retomar en: `/odd-verify JF-002` o `/odd-close JF-002`.

### 2026-12-06 (quinta verificación)
- Hecho (enmienda *Quinta verificación*): `HtmlText` reconoce un elemento con guion solo si se
  cierra, y trata cada apertura de `script`/`style`/… sin cierre propio como mención
  (`EscapeUnclosed`); `Markup.Remains` recibe la descripción original y detecta marcado escapado.
- Tests nuevos: `SRC_005_custom_element_mentions_without_closing_are_kept`,
  `SRC_005_unclosed_script_mention_before_real_script_keeps_the_rest`,
  `SRC_005_suite_accepts_escaped_markup_converted_as_content` (2 casos),
  `SRC_005_suite_rejects_escaped_description_left_unconverted` (3 casos), 2 casos más en
  `SRC_005_suite_rejects_leftover_markup`. 125 en `ContractTests`, pasan.
- Mutaciones (revertidas, archivos idénticos al original): elemento con guion siempre etiqueta →
  falla 1; `script` con cierre en cualquier lugar → falla 1; suite sin la descripción original →
  fallan 2.
- verify: `pwsh scripts/verify.ps1` → exit 0 (130 tests de backend + 3 de frontend).
- Falta / retomar en: `/odd-close JF-002`.

### 2026-12-06 (cierre)
- Hecho: la suite compara con los espacios colapsados (`Markup.IsEscapedContent`), decidido en la
  poda de TD-003.
- Tests: `SRC_005_suite_accepts_escaped_markup_whose_spaces_were_collapsed`. RED sin el arreglo
  (`Remains` devolvía `true`), GREEN con él. 126 en `ContractTests`.
- Fixture roto a propósito (URL `http` en `fake-board/ok.json`, revertido): fallan
  `SRC_002_apply_url_is_absolute_https` y `SRC_008_valid_fixture_loses_no_postings`.
- verify: `pwsh scripts/verify.ps1` → exit 0 (131 tests de backend + 3 de frontend).

---

## 4. Enmiendas

### 2026-12-06 — `AtsSource` lleva dos parámetros de tipo (sección 2, *Piezas*)
`AtsSource<TSettings, TResponse>` en lugar de `AtsSource<TSettings>`: cada ATS (Greenhouse, Lever,
Ashby) tiene su propia forma de respuesta y, sin `TResponse`, el adaptador tendría que deserializar
a mano. `IHasCompanyBoards` vive en `JobFinder.Sources`, junto a la clase base que lo usa, no en el
contrato. No cambia `IJobSource` ni los records. `docs/architecture.md` §2 y ADR-007 nombran
`AtsSource<TSettings>`: corregidos el mismo día con aprobación del usuario.

### 2026-12-06 — Detalles de implementación (sección 2)
- **Dependencias de una fuente:** los adaptadores reciben un único `SourceDependencies` (factory
  HTTP + logging), así agregar una dependencia común no cambia el constructor de cada fuente.
- **Descripción:** el adaptador entrega `DescriptionText` tal como viene (HTML o texto) y la clase
  base lo convierte (SRC-005).
- **Países o regiones fuera del vocabulario:** se **quitan** de la oferta (log de nivel Debug) en
  lugar de descartarla, porque desconocido es vacío (SRC-001). En consecuencia,
  `SRC_004_countries_are_iso_alpha2_and_regions_in_vocabulary` protege la salida, pero un
  fixture con códigos inválidos no lo hace fallar. Lo cubre `SRC_008_invalid_posting_is_discarded_and_logged`,
  que comprueba que `XX` y `MARS` se quitan y que `latam` se normaliza a `LATAM`.
- **Tests adicionales al plan:**
  - `SRC_008_valid_fixture_loses_no_postings`: evita que la validación descarte ofertas reales
    válidas;
  - `SRC_006_unexpected_shape_throws_source_response_exception` y
    `SRC_006_http_error_after_retries_throws_source_response_exception`;
  - `SRC_010_limits_are_per_source`;
  - `SRC_002_without_direct_ats_the_board_page_is_the_apply_url` y
    `SRC_002_base_keeps_direct_ats_as_apply_url`;
  - `SRC_005_plain_or_empty_input_is_preserved`.
- **Todos los tests de fuentes viven en `JobFinder.Sources.ContractTests`:** suite en `Contract/`,
  infraestructura en `Infrastructure/` y fuentes de prueba en `Fakes/`.

### 2026-12-06 — Correcciones de la verificación (secciones 1 y 2)
Aceptadas por el usuario tras `/odd-verify JF-002` ("resuelve los blockers, soluciona los warnings
y aplicas las sugerencias"). No cambian `IJobSource` ni los records del contrato.
- **SRC-006, alcance aclarado:** de una búsqueda solo salen `SourceResponseException`,
  `SourceRateLimitedException` o la cancelación del llamador. Timeout de intento o del cliente,
  circuito abierto, error de conexión, cuerpo ilegible, settings de ATS inválidos y cualquier error
  del adaptador se traducen a `SourceResponseException` con la causa como `InnerException`.
- **SRC-008:** una oferta `null`, o que falla al normalizarse, se descarta y se registra.
- **SRC-011:** el `User-Agent` por defecto es `JobFinder/0.1`: el anterior llevaba el usuario de
  GitHub del dueño. `RateLimitHandler` lo impone en cada intento.
- **SRC-010:** una petición por el cliente `job-sources` sin id de fuente se rechaza
  (`InvalidOperationException`, error de programación); ningún `IJobSource` puede recibir
  `IHttpClientFactory`, `HttpClient` ni un handler (test). Los tableros ATS vacíos o repetidos no
  generan llamadas.
- **SRC-002:** si el enlace directo al ATS es `http` y la página del agregador es `https`, aplica la
  del agregador y el directo queda de detalle.
- **SRC-005:** solo se trata como HTML lo que trae etiquetas HTML conocidas; si llega escapado se
  decodifica una vez y se convierte.
- **SRC-001 (sugerencias del validador):** se quitan, con log Debug, salario negativo o con mínimo
  mayor que máximo, moneda que no es código de 3 letras (se pasa a mayúsculas) y fecha de
  publicación anterior a 2000 o a más de un día en el futuro. Título y empresa se decodifican y
  colapsan espacios (SRC-003).
- **Resiliencia:** un circuito por dominio (`SelectPipelineByAuthority`); resuelve el riesgo "un
  solo cliente para todas las fuentes" en lo que respecta al circuito (los timeouts siguen
  compartidos).
- **Suite:** SRC-002, SRC-003 y SRC-004 miran lo que entrega el adaptador antes de la validación
  (`FetchUnvalidatedAsync`, interno); antes no podían fallar. SRC-001 sigue sin comprobación
  genérica en la suite: depende de cada fuente, así que cada adaptador real debe traer su propio
  `SRC_001_…` (se pide en `/add-source`, JF-003).
- **Ids únicos:** `SRC_009_source_ids_are_unique` sobre las fuentes reales y las de prueba.
- `SourceDependencies` suma `TimeProvider` (lo usa el validador para la fecha).

### 2026-12-06 — Segunda verificación (secciones 1 y 2)
Aceptadas por el usuario ("corrígelas en /odd-build JF-002"). No cambian el contrato.
- **SRC-010:** un `429` de la fuente es "límite alcanzado": `SourceRateLimitedException` con el
  `Retry-After` que pide la fuente (o la ventana declarada si no lo dice) y **sin reintentar**. Ajusta
  lo que ADR-007 dice de la resiliencia ("reintentos que respetan `Retry-After`"): sigue valiendo para
  `503` y otros transitorios, no para `429`, porque esperar o insistir contradice SRC-010.
- **SRC-011:** el `User-Agent` tampoco puede llevar URL (`://`, `www.`).
- **SRC-001:** valores de enum que no existen (modalidad, seniority, periodo de salario) quedan
  desconocidos.
- **SRC-005:** solo es HTML lo que trae etiquetas reconocibles (de cierre, sin atributos, o
  `br`/`hr`/`img`); dentro del HTML, un `<` que no abre una etiqueta conocida es texto; HTML mezclado
  con HTML escapado se convierte en varias pasadas; las celdas se separan. La suite reconoce HTML por
  etiquetas conocidas. Límite aceptado: `<p>a<b and c>d</p>` (HTML real con algo que parece etiqueta
  con atributos) sigue perdiendo `<b and c>`.
- **SRC-003:** título y empresa pierden las etiquetas HTML, no solo las entidades.
- **Para `/add-source` (JF-003):** cada fuente real trae su `SRC_001_…`, usa `ApplyLinks.Choose`, y
  en una ATS el `ExternalId` incluye el tablero si los ids pueden repetirse entre empresas.

### 2026-12-06 — Tercera verificación (secciones 1 y 2)
Aceptadas por el usuario ("Soluciona el bloqueante y los warnings y aplica los suggestions"), con
la recomendación de tratar lo escapado como contenido. **Reemplaza** lo que la enmienda *Segunda
verificación* decía de SRC-005 sobre "HTML mezclado con escapado en varias pasadas", que perdía texto.
- **SRC-005 / SRC-003 — una etiqueta escapada es contenido:** `&lt;script&gt;` en "previene XSS"
  queda como `<script>` en el texto. Se convierte una sola vez. Solo cuando la descripción entera
  llega escapada, sin ninguna etiqueta real (Greenhouse), se decodifica y se convierte, y aun así
  `script`, `style`, `template`, `noscript`, `iframe`, `textarea`, `title` y `xmp` quedan como texto.
  **Límite aceptado:** HTML real mezclado con HTML escapado deja la etiqueta escapada visible
  (`<p>Hola</p>&lt;b&gt;x&lt;/b&gt;` → `Hola` / `<b>x</b>`); no se pierde texto.
- **SRC-005 — más etiquetas:** se quitan las de Word con prefijo (`<o:p>`), `<?xml …>`, `iframe`,
  `wbr`, `input` y el resto de elementos HTML comunes; las entidades que quedan tras convertir (HTML
  escapado dos veces) se decodifican una vez más. La suite también detecta `<o:p>`, `<?xml`,
  `iframe`, `input` y `wbr`.
- **SRC-010 — `429`:** además de no reintentarse, no cuenta como falla del circuito y bloquea la
  fuente en el limitador hasta su `Retry-After` (segundos o fecha; si falta o ya pasó, la ventana
  declarada).
- **SRC-011:** el `User-Agent` solo admite tokens `Nombre/versión` separados por espacios (sin
  comentarios, correo, URL ni dominio).
- ADR-007 ajustado en los puntos 5 y 7 con nota de fecha y origen.

### 2026-12-06 — Cuarta verificación (secciones 1 y 2)
Aceptadas por el usuario ("resuelve los warnings y si hay suggestions aplícalos").
- **Suite, SRC-005:** "sin HTML" pasa a ser "sin marcado sin convertir": una etiqueta conocida
  abierta y cerrada, `br`, etiqueta de Word o `<?xml` (`Contract/Markup.cs`). Una mención suelta
  (`Use <div> and <script> tags`) es contenido y no hace fallar la suite.
- **Tests del `429`:** llevan `Timeout = 15 s`; sin el arreglo fallan por tiempo en lugar de colgar
  `verify`.
- **SRC-011:** el `User-Agent` termina en `\z` (sin salto de línea final) y la versión es numérica
  con sufijo opcional (`0.2-beta`), así no admite dominios. **Límite aceptado:** un nombre que sea un
  usuario (`alguien/1.0`) no se puede detectar.
- **SRC-005:**
  - las entidades sobrantes se decodifican **antes** de normalizar espacios (`&amp;nbsp;`);
  - en HTML real, un `script`/`style`/`template`… **sin cierre** es una mención y no se come el
    resto; con cierre se sigue quitando;
  - se quitan también etiquetas poco comunes (`nobr`, `menu`, `acronym`…) y elementos
    personalizados con guion (`custom-el`).
  - **Límite aceptado:** HTML real con algo que parece etiqueta con atributos (`<b and c>`,
    `<i love it`) pierde ese fragmento.

### 2026-12-06 — Quinta verificación (secciones 1 y 2)
Aceptadas por el usuario ("resuelve los warnings y aplica los suggestions"). Reemplaza lo que la
*Cuarta verificación* decía de los elementos personalizados y del `script` sin cierre.
- **SRC-005 — elementos con guion:** solo son etiqueta si su cierre `</nombre>` aparece en la
  descripción. Sin cierre son una mención y quedan como texto (`<ng-template>`, `<router-outlet>`).
- **SRC-005 — `script` sin cierre:** una apertura de `script`, `style`, `template`… es mención si
  no se cierra antes de la siguiente apertura del mismo elemento. Así una mención seguida de un
  `<script>…</script>` real tampoco se come el texto.
- **Suite, SRC-005:** el chequeo compara con la descripción que entregó el adaptador
  (`Markup.Remains(texto, original)`):
  - se acepta el marcado que la fuente mandó **como contenido**: escapado dentro de HTML real, o
    escapado dos veces (`&lt;strong&gt;bold&lt;/strong&gt;` → `<strong>bold</strong>`);
  - se rechaza también el marcado que quedó escapado sin convertir (`&lt;p&gt;`, `&#60;strong`);
  - la comparación colapsa espacios en ambos lados, porque la conversión los colapsa (arreglado en
    el cierre; antes era un falso positivo).

---

## 5. Cierre
Cerrado el 2026-12-06.

- **Implementado:**
  - `Sources.Abstractions` como contrato puro: `IJobSource`, records, enums, `Regions`,
    `CountryCodes` y excepciones tipadas, sin paquetes ni referencias.
  - Clases base `JsonApiSource<TResponse>` y `AtsSource<TSettings, TResponse>`: hacen el HTTP,
    traducen las fallas a las dos excepciones del contrato, convierten el HTML, validan y deduplican.
    Un adaptador solo implementa `BuildRequest` y `Map`.
  - `HtmlText` (AngleSharp), `ApplyLinks`, `JobPostingValidator`.
  - Cliente `job-sources` con resiliencia estándar, circuito por dominio y `429` sin reintento;
    `RateLimitHandler` dentro de la resiliencia; limitador en memoria con bloqueo por `Retry-After`.
  - `SourcesOptions` con `ValidateOnStart` y `User-Agent` genérico `JobFinder/0.1`.
  - Registro automático por escaneo (`AddJobSources`), llamado desde `Program.cs`.
  - Suite `JobSourceContractTests<TSource>` y dos fuentes de prueba (`FakeBoardSource`,
    `FakeAtsSource`) con fixtures.
  - Arreglo en `verify.ps1`: un restore fallido ya no se toma como éxito.
- **Verificado:**
  - Las 12 reglas tienen tests con su ID, listados en `docs/rules/sources.md`; todos pasaron.
  - `pwsh scripts/verify.ps1` → exit 0: 131 tests de backend (126 en `ContractTests`) y 3 de
    frontend, tras los arreglos de la quinta verificación y del cierre.
  - Criterios de aceptación: cumplidos. Al romper el fixture (URL `http`) fallan
    `SRC_002_apply_url_is_absolute_https` y `SRC_008_valid_fixture_loses_no_postings` (reprobado en
    el cierre). `Abstractions` sin referencias lo cubre el test de arquitectura de JF-001.
  - Cinco rondas de `/odd-verify` con revisión independiente. La última quedó sin bloqueantes; sus
    dos advertencias y sus sugerencias se resolvieron (enmienda *Quinta verificación*).
- **Pendiente:**
  - JF-003: cada fuente real trae su `SRC_001_…`, usa `ApplyLinks.Choose`, y en las ATS el
    `ExternalId` incluye el tablero; `/add-source` debe pedirlo. `SRC_009_every_source_is_in_catalog`
    empieza a comprobar algo con la primera fuente real.
  - JF-005: contador de límite persistido (ya en el backlog).
  - TD-003 (límites de `HtmlText` y de la suite): el falso positivo de la suite se arregló en el
    cierre; la deuda se descartó y los otros tres quedan como límites aceptados en
    `docs/rules/sources.md`, que se reabren si un fixture real los muestra.
  - TD-001 (cobertura): pasa a JF-013 (piso de cobertura en `Sources` que solo sube).
  - TD-004: `SettingsType` como `Type?` acopla el contrato a reflexión; revisar en JF-004.
  - TD-005: los timeouts siguen compartidos entre fuentes (un solo cliente); pasar a clientes por
    fuente si alguna lo necesita.
