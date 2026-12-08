# Reglas — Fuentes (`SRC`)

Contrato de fuentes y adaptadores. Autoridad técnica: `docs/architecture.md` §2 y ADR-007.
Los tests marcados *(suite)* son de `JobSourceContractTests<TSource>` y corren para cada fuente.

### SRC-001 — Lo que la fuente no dice queda vacío, nunca supuesto
Países, regiones, salario, seniority y modalidad quedan vacíos o `Unknown` si la fuente no los da.
Lo inverosímil también queda desconocido, con log Debug: un valor de enum no definido, un salario
negativo o con mínimo mayor que máximo, una moneda que no es código de 3 letras, y una fecha de
publicación anterior a 2000 o a más de un día en el futuro. Países y regiones fuera del vocabulario
se quitan de la oferta. Cada fuente real trae además su propio `SRC_001_…` sobre su fixture.
- **Feature:** JF-002
- **Test:** `SRC_001_unknown_fields_stay_empty` · `SRC_001_undefined_enum_values_are_unknown` ·
  `SRC_001_defined_enum_values_are_kept` · `SRC_001_inconsistent_salary_is_unknown` ·
  `SRC_001_consistent_salary_is_kept` · `SRC_001_currency_is_iso_code_or_unknown` ·
  `SRC_001_implausible_published_at_is_unknown` · `SRC_001_plausible_published_at_is_kept`

### SRC-002 — La URL para aplicar es absoluta y `https`, y prefiere el ATS directo
Si la fuente da el formulario directo del ATS y también su propia página, la URL para aplicar es la
del ATS y la otra queda como URL de detalle (`ApplyLinks.Choose`). Excepción: si el directo es
`http` y la página de la fuente es `https`, se invierten.
- **Feature:** JF-002
- **Test:** `SRC_002_apply_url_is_absolute_https` *(suite)* ·
  `SRC_002_direct_ats_url_wins_over_board_page` ·
  `SRC_002_without_direct_ats_the_board_page_is_the_apply_url` ·
  `SRC_002_https_board_page_wins_over_http_direct_ats` · `SRC_002_base_keeps_direct_ats_as_apply_url`

### SRC-003 — Título, empresa e identificador externo no vacíos; el identificador no se repite
Título y empresa llegan como texto de una línea: sin etiquetas HTML, con entidades decodificadas y
espacios colapsados. Un título hecho solo de entidades y espacios es vacío. Una etiqueta escapada
(`&lt;script&gt;`) es contenido.
- **Feature:** JF-002
- **Test:** `SRC_003_required_fields_present_and_external_id_unique` *(suite)* ·
  `SRC_003_title_and_company_entities_are_decoded` · `SRC_003_title_and_company_lose_html_tags` ·
  `SRC_003_title_made_only_of_entities_and_spaces_is_rejected` ·
  `SRC_003_escaped_tag_mention_in_title_is_kept`

### SRC-004 — Países en ISO 3166-1 alfa-2 y regiones de una lista cerrada
Países como `CO`; regiones de `Regions` (`LATAM`, `AMERICAS`, `EUROPE`, `WORLDWIDE`…).
- **Feature:** JF-002
- **Test:** `SRC_004_countries_are_iso_alpha2_and_regions_in_vocabulary` *(suite)*

### SRC-005 — La descripción llega como texto plano, sin HTML; la limpia la clase base
El adaptador entrega la descripción tal como viene y la clase base la convierte (`HtmlText`):
- solo es HTML lo que trae etiquetas reconocibles; un `<` que no abre una etiqueta es texto
  (`List<string>`, `a<b`);
- una etiqueta escapada es contenido y se convierte una sola vez; una descripción escapada entera,
  sin etiquetas reales, se decodifica y se convierte, salvo `script`, `style`, `template`… que
  quedan como texto;
- una mención sin cierre (`<script>` suelto, `<ng-template>`) es texto y no se come lo que sigue;
- se quitan etiquetas de Word (`<o:p>`, `<?xml`), las poco comunes y los elementos con guion que se
  cierran; las celdas de tabla se separan; las entidades sobrantes se decodifican antes de colapsar
  espacios.

La suite rechaza marcado sin convertir (etiqueta abierta y cerrada, `br`, Word, `<?xml`, o etiqueta
escapada como `&lt;p&gt;`), salvo el que la fuente mandó como contenido.

**Límites aceptados** (TD-003, descartada el 2026-12-06): son ambigüedades del texto, no errores, y
se reabren solo si un fixture real las muestra.
- HTML real mezclado con HTML escapado deja visible la etiqueta escapada: se prefiere mostrarla a
  adivinar y perder texto.
- `<p>a<b and c>d</p>` pierde `<b and c>`: para HTML5 es un `<b>` con atributos, y tratarlo como
  texto rompería `<b class="x">` reales.
- Un elemento con guion que aparece cerrado en un lugar y suelto en otro pierde la mención suelta:
  estos elementos se anidan, así que no se puede saber cuál apertura es la mención.
- **Feature:** JF-002
- **Test:** `SRC_005_description_has_no_html` *(suite)* ·
  `SRC_005_html_to_text_keeps_paragraphs_and_decodes_entities` ·
  `SRC_005_plain_or_empty_input_is_preserved` · `SRC_005_escaped_markup_inside_real_html_is_content` ·
  `SRC_005_escaped_tag_mentions_are_kept` · `SRC_005_word_and_unlisted_tags_are_removed` ·
  `SRC_005_double_escaped_spaces_are_collapsed` · `SRC_005_double_escaped_entities_inside_html_are_decoded` ·
  `SRC_005_double_escaped_html_is_converted` · `SRC_005_unclosed_script_mention_in_html_keeps_the_rest` ·
  `SRC_005_unclosed_script_mention_before_real_script_keeps_the_rest` ·
  `SRC_005_closed_script_is_still_removed` · `SRC_005_rare_and_custom_tags_are_removed` ·
  `SRC_005_custom_element_mentions_without_closing_are_kept` ·
  `SRC_005_angle_brackets_inside_html_are_kept_as_text` · `SRC_005_table_cells_are_separated` ·
  `SRC_005_suite_accepts_tag_mentions` · `SRC_005_suite_rejects_leftover_markup` ·
  `SRC_005_suite_accepts_escaped_markup_converted_as_content` ·
  `SRC_005_suite_accepts_escaped_markup_whose_spaces_were_collapsed` ·
  `SRC_005_suite_rejects_escaped_description_left_unconverted`

### SRC-006 — Respuesta vacía: cero ofertas; respuesta rota: `SourceResponseException`
De una búsqueda solo salen `SourceResponseException`, `SourceRateLimitedException` o la cancelación
del llamador. Timeout, circuito abierto, error de conexión, cuerpo ilegible, settings de ATS
inválidos y cualquier error del adaptador se traducen a `SourceResponseException` con la causa
como `InnerException`. El circuito es por dominio.
- **Feature:** JF-002
- **Test:** `SRC_006_empty_response_yields_no_postings` *(suite)* ·
  `SRC_006_malformed_response_throws_source_response_exception` *(suite)* ·
  `SRC_006_unexpected_shape_throws_source_response_exception` ·
  `SRC_006_http_error_after_retries_throws_source_response_exception` ·
  `SRC_006_attempt_timeout_becomes_source_response_exception` ·
  `SRC_006_http_client_timeout_becomes_source_response_exception` ·
  `SRC_006_open_circuit_is_reported_and_isolated_per_host` ·
  `SRC_006_unreadable_body_becomes_source_response_exception` ·
  `SRC_006_invalid_ats_settings_throws_source_response_exception` ·
  `SRC_006_unexpected_error_becomes_source_response_exception`

### SRC-007 — Una búsqueda cancelada se detiene sin seguir llamando a la fuente
- **Feature:** JF-002
- **Test:** `SRC_007_cancellation_stops_enumeration` *(suite)* · `SRC_007_cancellation_skips_remaining_boards`

### SRC-008 — Una oferta inválida se descarta y se registra, sin tumbar el resto
Incluye la oferta `null` y la que falla al normalizarse. Un `ExternalId` repetido conserva la
primera. Con un fixture real válido no se descarta ninguna.
- **Feature:** JF-002
- **Test:** `SRC_008_invalid_posting_is_discarded_and_logged` · `SRC_008_null_posting_is_discarded_and_logged` ·
  `SRC_008_duplicate_external_id_keeps_first` · `SRC_008_valid_fixture_loses_no_postings` *(suite)*

### SRC-009 — Cada fuente declara id estable, límite y atribución, y coincide con `docs/sources.md`
Los ids son únicos. El chequeo contra el catálogo aplica desde la primera fuente real (JF-003).
- **Feature:** JF-002
- **Test:** `SRC_009_descriptor_is_valid` *(suite)* · `SRC_009_every_source_is_in_catalog` ·
  `SRC_009_source_ids_are_unique`

### SRC-010 — Nunca se supera el límite de una fuente
Sin cupo se corta con `SourceRateLimitedException`, sin esperar ni reintentar; cada intento de la
resiliencia cuenta. Un `429` de la fuente también es "límite alcanzado": no se reintenta, no abre
el circuito y bloquea la fuente hasta su `Retry-After` (segundos o fecha; si falta o ya pasó, la
ventana declarada). Una petición sin id de fuente se rechaza; ninguna fuente recibe su propio
cliente HTTP; los tableros ATS vacíos o repetidos no generan llamadas. Desde JF-005 el contador se
guarda en la base (SRC-013).
- **Feature:** JF-002
- **Test:** `SRC_010_call_beyond_limit_is_rejected_without_waiting` · `SRC_010_each_retry_attempt_counts` ·
  `SRC_010_window_resets_after_period` · `SRC_010_limits_are_per_source` ·
  `SRC_010_request_without_source_is_rejected` · `SRC_010_sources_cannot_receive_their_own_http_client` ·
  `SRC_010_repeated_or_empty_boards_are_requested_once` ·
  `SRC_010_source_429_is_reported_as_limit_without_retrying` ·
  `SRC_010_source_429_does_not_open_the_circuit` · `SRC_010_source_429_blocks_the_source_until_retry_after` ·
  `SRC_010_source_429_with_retry_after_date_is_honored` ·
  `SRC_010_source_429_without_retry_after_uses_declared_window` ·
  `SRC_010_source_429_with_past_retry_after_date_uses_declared_window`

### SRC-011 — Las llamadas salen con un `User-Agent` genérico, sin datos personales
Por defecto `JobFinder/0.1`. Solo admite tokens `Nombre/versión` (versión numérica con sufijo
opcional), sin comentarios, correo, URL ni dominio; se valida al arrancar y `RateLimitHandler` lo
impone en cada intento. **Límite aceptado:** un nombre que sea un usuario (`alguien/1.0`) no se
detecta.
- **Feature:** JF-002
- **Test:** `SRC_011_requests_use_generic_user_agent` · `SRC_011_adapter_cannot_override_user_agent` ·
  `SRC_011_user_agent_with_personal_data_fails_on_start` · `SRC_011_generic_product_tokens_are_valid`

### SRC-012 — Una fuente queda disponible con solo existir en el proyecto de fuentes
- **Feature:** JF-002
- **Test:** `SRC_012_sources_are_registered_by_assembly_scan`

### SRC-013 — El contador de límite y el bloqueo por `429` de cada fuente persisten
Sobreviven a un reinicio de la API: el limitador carga el estado guardado antes de la primera
llamada y guarda cada cambio antes de dejarla salir. Si no puede cargar o guardar, la llamada no
sale (ADR-009). El almacén en base gana sobre el de memoria sin importar el orden de registro.
- **Feature:** JF-005
- **Test:** `SRC_013_rate_limit_survives_restart` · `SRC_013_block_from_429_survives_restart` ·
  `SRC_013_call_does_not_go_out_when_state_cannot_be_saved` · `SRC_013_sources_are_not_called_until_state_loads` ·
  `SRC_013_api_keeps_rate_limit_state_in_the_database` ·
  `SRC_013_database_store_wins_regardless_of_registration_order`

### SRC-014 — Cada fuente declara su caché: frescura y, si sus términos la fijan, antigüedad máxima
`CachePolicy(FreshFor, MaxAge)` en el descriptor; coincide con la sección "Caché" de
`docs/sources.md` (Get on Board: 1 h y 24 h).
- **Feature:** JF-005
- **Test:** `SRC_014_every_source_declares_cache_policy` · `SRC_014_cache_policy_matches_catalog`

### SRC-015 — La fecha de vencimiento solo se publica si la API la da
Himalayas y Jobicy mapean `expiryDate` a `JobPosting.ExpiresAt`; el resto queda vacío (SRC-001). La
clase base vacía un vencimiento anterior a la publicación.
- **Feature:** JF-010
- **Test:** `SRC_015_himalayas_maps_expiry_date` · `SRC_015_jobicy_maps_expiry_date` ·
  `SRC_015_getonbrd_without_expiry_leaves_it_empty` · `SRC_015_remotive_without_expiry_leaves_it_empty` ·
  `SRC_015_expiry_is_never_before_publication` *(suite)* · `SRC_015_expiry_before_publication_is_dropped` ·
  `SRC_015_consistent_expiry_is_kept`

### SRC-016 — Una fuente puede ofrecer consulta de estado con su propio límite
`IJobStatusSource.GetStatusesAsync` responde `Open`, `Closed` o `Unknown` por oferta y respeta los
términos declarados en `StatusCheckPolicy(BatchSize, RateLimit, AvoidMinuteZero)`. Jobicy:
`/api/jobs/status`, lotes de hasta 100, 10 lotes/hora, nunca en el minuto 00. El rate limit usa la
clave `<id>/status`, independiente del cupo de búsqueda. Una fuente declara `StatusCheck` solo si
implementa `IJobStatusSource`, y los términos del catálogo (`docs/sources.md`, sección "Ofertas
cerradas") coinciden con el código.
- **Feature:** JF-010
- **Test:** `SRC_016_jobicy_status_maps_active_closed_unknown` · `SRC_016_jobicy_closed_and_missing_ids` ·
  `SRC_016_status_batches_at_most_100` · `SRC_016_status_has_its_own_rate_limit` ·
  `SRC_016_status_failures_are_typed` · `SRC_016_status_policy_matches_the_capability` *(suite)* ·
  `SRC_016_closure_capabilities_match_catalog`
