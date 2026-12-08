# Reglas — Búsqueda (`JOB`)

Búsqueda con un perfil, elegibilidad, filtros, puntaje, duplicados, "nuevas", caché por fuente y
retiro por términos. Nacen en [JF-005](../features/JF-005-ejecutar-busqueda.md); sus *Enmiendas*
fijan el detalle de construcción.

### JOB-001 — "Buscar" corre la versión vigente de un perfil activo y guarda la ejecución
Corre contra las fuentes del perfil (todas si no eligió ninguna) y guarda perfil, versión, fecha y
el estado de cada fuente: consultada, sin llamar (respuesta reciente), limitada hasta Y o falló, con
la antigüedad de los datos guardados si se usaron. Un perfil archivado no se busca; uno inexistente
da 404. Las búsquedas corren una a la vez. Las ejecuciones anteriores se abren como quedaron (foto
de cada enlace), salvo lo retirado por JOB-011, y la lista cuenta lo mismo que se ve al abrirlas.
- **Feature:** JF-005
- **Test:** `JOB_001_run_uses_current_version_and_records_source_status` ·
  `JOB_001_archived_profile_cannot_run` · `JOB_001_runs_only_profile_sources_or_all` ·
  `JOB_001_lists_previous_runs_and_opens_one` · `JOB_001_unknown_profile_or_run_is_not_found` ·
  `JOB_001_concurrent_runs_both_finish_and_share_the_call` ·
  `JOB_001_previous_run_shows_postings_as_they_were` ·
  `JOB_001_run_summary_counts_what_the_detail_shows` ·
  `JOB_001_search_button_runs_and_opens_results` (Web) · `JOB_001_archived_profile_has_no_search_button` (Web)

### JOB-002 — Una oferta es elegible si nombra el país, una región que lo contiene o `WORLDWIDE`
`CO` está en `LATAM` y en `AMERICAS`. Si nombra países o regiones y ninguno incluye al usuario, no es
elegible y no se muestra.
- **Feature:** JF-005
- **Test:** `JOB_002_eligible_by_country_region_or_worldwide` ·
  `JOB_002_named_places_without_user_are_not_eligible` · `JOB_002_region_membership_uses_known_country_codes`

### JOB-003 — Las regiones aceptadas del perfil restringen la elegibilidad
Si hay alguna, la oferta es elegible solo si nombra el país de residencia, o incluye una región
aceptada que contiene ese país, o es `WORLDWIDE` y `WORLDWIDE` está entre las aceptadas. Sin regiones
aceptadas vale JOB-002.
- **Feature:** JF-005
- **Test:** `JOB_003_accepted_regions_restrict` · `JOB_003_worldwide_only_when_accepted`

### JOB-004 — Una oferta sin países ni regiones se muestra como "Elegibilidad sin confirmar"
No se descarta.
- **Feature:** JF-005
- **Test:** `JOB_004_unknown_location_is_kept_unconfirmed` · `JOB_004_shows_unconfirmed_badge` (Web)

### JOB-005 — [DEPRECATED] 2026-12-08 → JOB-015
Lo que choca con el perfil se descarta; lo que la oferta no dice, se queda. Debe contener al menos
una palabra clave o término de título (título o descripción; filtro local para todas las fuentes).
Se descarta si contiene una palabra excluida, si es más vieja que la ventana de publicación, si su
modalidad o seniority no están entre las aceptadas, o si su salario máximo es menor que el mínimo
del perfil **en la misma moneda** (mes ×12, hora ×2080). El idioma no filtra.
- **Feature:** JF-005
- **Test:** `JOB_005_requires_a_keyword_or_title_term` · `JOB_005_excluded_terms_discard` ·
  `JOB_005_stated_mismatch_discards_unknown_keeps` · `JOB_005_salary_compares_same_currency_by_year` ·
  `JOB_005_language_does_not_filter`

### JOB-006 — Puntaje de 0 a 100, explicado factor por factor y determinista
Términos de título hasta 30; palabras clave en el título hasta 20 y en la descripción hasta 20
(proporción; sin una de las listas, su peso pasa a la otra); elegibilidad confirmada 10, modalidad 5,
seniority 5, salario en la moneda del perfil que llega al mínimo 5; recencia 5 si es de hoy, bajando
a 0 a los 14 días (días de calendario UTC). Palabra completa, sin mayúsculas ni tildes. Textos en
español. Cada ejecución guarda el puntaje que calculó; no se recalcula hacia atrás.
- **Feature:** JF-005
- **Test:** `JOB_006_score_explains_every_point` · `JOB_006_unconfirmed_and_unknown_add_nothing` ·
  `JOB_006_whole_word_accent_insensitive_match` · `JOB_006_missing_title_terms_moves_weight_to_keywords` ·
  `JOB_006_score_is_deterministic` · `JOB_006_factor_details_use_spanish_labels` ·
  `JOB_006_shows_score_breakdown` (Web)

### JOB-007 — La misma oferta en varias fuentes se agrupa, no se fusiona
Misma URL para aplicar normalizada (sin tracking, sin barra final, dominio en minúsculas), o misma
empresa y título normalizados (sin sufijos societarios) con publicaciones a no más de 14 días si
ambas la dicen. Solo se agrupa con otras fuentes: dentro de una fuente manda el `ExternalId`. Si
varios grupos coinciden, gana siempre el mismo.
- **Feature:** JF-005
- **Test:** `JOB_007_groups_by_normalized_apply_url` · `JOB_007_groups_by_company_and_title_within_14_days` ·
  `JOB_007_different_titles_stay_separate`

### JOB-008 — Cada oferta muestra cada fuente con su nombre y su propio enlace
El enlace es el que entrega el adaptador, sin cambios; el usuario elige desde cuál aplicar. Cada
fuente conserva sus datos tal como los dio. Las regiones se muestran en español y una lista larga de
países se resume.
- **Feature:** JF-005
- **Test:** `JOB_008_group_keeps_each_source_posting_and_link` · `JOB_008_card_links_each_source_by_name` (Web) ·
  `JOB_008_place_shows_regions_in_spanish_and_short_country_lists` (Web) ·
  `JOB_008_alternate_link_subtitle_ignores_case` (Web)

### JOB-009 — "Nueva" es un grupo que el perfil no vio en ninguna ejecución anterior
Por perfil, cualquier versión; se guarda la primera vez vista. Lo que desaparece y vuelve no es nuevo,
aunque se haya retirado por JOB-011 (la identidad del grupo sobrevive como hash, sin contenido). Se
ordena por puntaje o primera vez vista, con desempate fijo por grupo.
- **Feature:** JF-005
- **Test:** `JOB_009_new_only_when_group_unseen_for_profile` · `JOB_009_reappearing_posting_is_not_new` ·
  `JOB_009_retired_getonbrd_posting_that_returns_is_not_new` · `JOB_009_equal_scores_order_by_group` ·
  `JOB_009_equal_scores_newer_first_seen_goes_first` · `JOB_009_filters_only_new` (Web) ·
  `JOB_009_sorts_by_first_seen` (Web)

### JOB-010 — Se reusa la última respuesta buena de cada fuente
Se guarda por consulta (palabras clave sin importar su orden). Si tiene menos de la frescura que
declara la fuente (SRC-014), se usa sin llamar. Si la fuente está limitada o falla, se usa la última
guardada, de cualquier antigüedad, marcada "datos de hace X"; si no hay, la fuente queda sin datos y
la búsqueda sigue.
- **Feature:** JF-005
- **Test:** `JOB_010_fresh_cache_skips_the_call` · `JOB_010_limited_or_failed_source_uses_saved_response_with_age` ·
  `JOB_010_without_saved_response_source_has_no_data` · `JOB_010_query_ignores_term_order` ·
  `JOB_010_query_hash_changes_with_terms` · `JOB_010_shows_source_status` (Web)

### JOB-011 — Lo de una fuente con antigüedad máxima no se usa, muestra ni guarda pasado ese plazo
Get on Board (24 h): nunca se usa una respuesta suya de 24 h o más; sus ofertas sin confirmar en 24 h
se retiran (al arrancar, cada hora y al buscar) y no se muestran aunque el retiro no haya corrido; su
enlace sale del grupo y, si la explicación del puntaje salió de esa oferta, se vacía (el número
queda). No se guarda en la foto de la ejecución. Lo de una fuente que ya no está registrada usa el
plazo más corto conocido y nunca más de 24 h. Las postulaciones las decide JF-006.
- **Feature:** JF-005
- **Test:** `JOB_011_getonbrd_response_older_than_24h_is_not_used` ·
  `JOB_011_unconfirmed_getonbrd_postings_are_removed_after_24h` · `JOB_011_removal_runs_at_startup` ·
  `JOB_011_detail_hides_getonbrd_postings_unconfirmed_for_24h` ·
  `JOB_011_detail_hides_explanation_of_expired_getonbrd_before_removal` ·
  `JOB_011_removal_clears_explanations_taken_from_getonbrd` · `JOB_011_identities_keep_no_posting_content` ·
  `JOB_011_hourly_removal_waits_for_a_running_search` · `JOB_011_unknown_source_is_treated_as_the_strictest` ·
  `JOB_011_unknown_source_is_hidden_when_read` · `JOB_011_unknown_source_max_age_has_a_fixed_floor` ·
  `JOB_011_retired_explanation_says_why` (Web)

### JOB-012 — Bloquear una empresa la saca de todas las búsquedas siguientes
Lista global, compara el nombre normalizado como JOB-007 (sin mayúsculas, tildes ni sufijos
societarios). Al bloquear, si la empresa tiene postulaciones, se avisa cuántas y que no les pasa
nada. Desbloquear la vuelve a mostrar desde la siguiente búsqueda.
- **Feature:** JF-010
- **Test:** `JOB_012_blocked_company_is_left_out_of_every_profile` · `JOB_012_company_match_is_normalized` ·
  `JOB_012_block_reports_applications_and_keeps_them` · `JOB_012_unblock_shows_it_again` ·
  `JOB_012_blocking_twice_is_one_entry_and_name_is_required` · `JOB_012_card_blocks_company` (Web)

### JOB-013 — Ocultar una oferta saca su grupo de las búsquedas siguientes
Con un motivo opcional, en todos los perfiles. Una oferta con postulación no se puede ocultar (409).
Desocultar la vuelve a mostrar desde la siguiente búsqueda.
- **Feature:** JF-010
- **Test:** `JOB_013_hidden_group_is_left_out_of_later_runs` · `JOB_013_group_with_application_cannot_be_hidden` ·
  `JOB_013_unhide_shows_it_again` · `JOB_013_unknown_group_is_not_found` ·
  `JOB_013_card_hides_with_optional_reason` (Web) · `JOB_013_hide_without_reason_sends_null` (Web) ·
  `JOB_013_applied_card_has_no_hide_button` (Web)

### JOB-014 — Lo oculto, bloqueado y cerrado se ve en una lista y se deshace
Con fecha y motivo, desde una página que permite desocultar o desbloquear. Las ejecuciones anteriores
se abren como quedaron (JOB-001), con la marca "Oculta", "Empresa bloqueada" o "Cerrada" en lo que
hoy lo está. Una oferta oculta, bloqueada o cerrada no cuenta en el total ni como "nueva" de las
búsquedas siguientes.
- **Feature:** JF-010
- **Test:** `JOB_014_previous_run_marks_hidden_blocked_and_closed` · `JOB_014_hidden_and_closed_do_not_count_as_new` ·
  `JOB_014_list_page_undoes` (Web) · `JOB_014_previous_run_shows_marks` (Web)

### JOB-015 — Con palabras clave, una oferta sin ninguna de ellas no entra por un término de título
Si el perfil tiene palabras clave, la oferta debe contener **al menos una** (título o descripción);
los términos de título solo suman puntaje. Si el perfil no tiene palabras clave, debe contener al
menos un término de título. El resto de JOB-005 sigue: palabra excluida descarta; ventana de
publicación, modalidad/seniority declarados y salario máximo menor que el mínimo del perfil (misma
moneda, mes ×12, hora ×2080) también descartan. El idioma no filtra.
- **Feature:** JF-010
- **Test:** `JOB_015_with_keywords_a_title_term_alone_is_not_enough` ·
  `JOB_015_without_keywords_a_title_term_is_required` · `JOB_015_title_terms_still_add_score` ·
  `JOB_015_excluded_terms_discard` · `JOB_015_stated_mismatch_discards_unknown_keeps` ·
  `JOB_015_salary_compares_same_currency_by_year` · `JOB_015_language_does_not_filter`
- **Supersedes:** JOB-005

### JOB-016 — Una oferta está cerrada si vence, su fuente lo confirma o falta en un listado completo
Cierra por (a) `ExpiresAt` pasado, (b) `/api/jobs/status` de la fuente que la da por cerrada, o
(c) ausencia en una respuesta nueva de una fuente que entrega el listado completo (Remotive, rechaza
la respuesta si `job-count` ≠ `total-job-count`). Desaparecer del feed de cualquier otra fuente
**no** la cierra, y "estado desconocido" tampoco. Una oferta cerrada no aparece en las búsquedas
siguientes. El cierre es reversible por el mismo camino que la cerró: `Expired` reabre con fecha
futura, `Source` con respuesta abierta, `Absent` con listado completo nuevo que la trae. Nunca se
pide la página de una oferta para saberlo. La pasada de estado (SRC-016) corre como máximo una vez
por hora, fuera del minuto 00.
- **Feature:** JF-010
- **Test:** `JOB_016_expired_posting_is_left_out` · `JOB_016_source_closed_posting_is_left_out` ·
  `JOB_016_unknown_status_does_not_close` · `JOB_016_status_pass_runs_hourly_in_batches_off_minute_zero` ·
  `JOB_016_missing_from_complete_remotive_response_closes` ·
  `JOB_016_missing_from_partial_or_other_feeds_does_not_close` ·
  `JOB_016_closed_posting_reopens_when_the_source_returns_it_open` ·
  `JOB_016_remotive_declares_a_complete_listing` ·
  `JOB_016_listing_complete_source_rejects_partial_response`
