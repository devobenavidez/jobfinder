# Reglas — Postulaciones (`APP`)

Registro y seguimiento de postulaciones: marcar desde un resultado o a mano, estados, "Sin
respuesta", archivar y eliminar, y qué se guarda de la oferta según los términos de su fuente.
Nacen en [JF-006](../features/JF-006-postulaciones.md); sus *Enmiendas* fijan el detalle de
construcción. El porqué del snapshot está en ADR-010.

### APP-001 — "Marcar como postulada" desde el enlace de una fuente, una vez por oferta
Se hace desde el enlace de una fuente en la tarjeta de resultados y guarda la fuente y el enlace
desde el que se aplicó, el perfil y la versión de la búsqueda, la etiqueta de CV del perfil, la
fecha y el snapshot (APP-007). Una oferta (grupo) se marca una sola vez: si ya tiene postulación,
aunque llegue por otra fuente, en otra búsqueda o con dos marcas a la vez, se lleva a la existente.
- **Feature:** JF-006
- **Test:** `APP_001_mark_applied_stores_source_link_profile_version_and_cv` ·
  `APP_001_same_group_is_marked_once` · `APP_001_concurrent_marks_create_one_application` ·
  `APP_001_long_source_title_and_link_are_kept_without_error` ·
  `APP_001_mark_applied_button_creates_application` (Web)

### APP-002 — Se registra a mano una postulación hecha fuera de la app
Título, empresa y fecha obligatorios (por defecto hoy, nunca posterior a hoy); URL, fuente como
texto libre, etiqueta de CV, perfil y descripción pegada por el usuario, opcionales.
- **Feature:** JF-006
- **Test:** `APP_002_manual_application_requires_title_company_and_date` ·
  `APP_002_manual_rejects_future_date_and_long_url` · `APP_002_manual_form_creates_application` (Web) ·
  `APP_002_manual_form_rejects_a_future_date` (Web)

### APP-003 — Sin cambios por N días se marca "Sin respuesta"
Solo en Postulada o En proceso. N viene de la versión vigente del perfil ("Días para 'sin
respuesta'"); 21 si la postulación no tiene perfil. Solo un cambio de estado o una nota agregada a
mano reinician el reloj; archivar o corregir datos no. En una manual, el reloj corre desde la fecha
de postulación. La marca se calcula al leer, se quita sola con el siguiente cambio y nunca archiva
ni elimina.
- **Feature:** JF-006
- **Test:** `APP_003_marks_stale_after_n_days_without_change` · `APP_003_final_states_are_never_stale` ·
  `APP_003_note_or_status_change_resets_the_clock` · `APP_003_archive_or_edit_does_not_reset_the_clock` ·
  `APP_003_manual_without_profile_uses_21_days` · `APP_003_manual_clock_starts_at_the_applied_date` ·
  `APP_003_stale_days_come_from_the_current_profile_version` ·
  `APP_003_manual_date_is_midnight_in_the_user_time_zone`

### APP-004 — Estados y transiciones, con historial
Postulada (inicial), En proceso, Oferta y los finales Aceptada, Rechazada y Retirada. Desde
Postulada, En proceso u Oferta se pasa a cualquier estado posterior o final. Un estado final no
cambia, salvo "Reabrir", que vuelve al estado anterior. Cada cambio queda en el historial con fecha
y nota opcional. Dos cambios a la vez sobre la misma postulación no se aplican los dos.
- **Feature:** JF-006
- **Test:** `APP_004_allowed_transitions` · `APP_004_reopen_returns_to_the_state_before_the_final_one` ·
  `APP_004_final_state_changes_only_by_reopen` · `APP_004_history_records_each_change_with_note` ·
  `APP_004_status_is_required` · `APP_004_concurrent_changes_do_not_both_apply` ·
  `APP_004_history_shows_each_change_with_note` (Web)

### APP-005 — Archivar saca de la lista activa sin perder nada
Conserva estado, historial y snapshot; se ve con el filtro "Archivadas" y se puede desarchivar. La
lista se filtra por estado, perfil, "Sin respuesta" y "Archivadas".
- **Feature:** JF-006
- **Test:** `APP_005_archive_keeps_everything_and_hides_from_active` · `APP_005_list_filters_by_status_and_profile`

### APP-006 — Eliminar es solo una acción explícita del usuario, con confirmación
Borra para siempre la postulación con su historial y su snapshot, tras confirmar en la página
("Sí, eliminar definitivamente"). Nada lo hace solo: ni el retiro de JOB-011, ni "Sin respuesta",
ni ningún proceso archiva o elimina una postulación. Las ejecuciones de búsqueda no se tocan.
- **Feature:** JF-006
- **Test:** `APP_006_delete_removes_application_and_history` ·
  `APP_006_retirement_and_staleness_never_remove_applications` · `APP_006_delete_asks_for_confirmation` (Web)

### APP-007 — El snapshot depende de los términos de la fuente
De una fuente sin antigüedad máxima se guarda completo (título, empresa, descripción, ubicación,
salario y enlaces). De una con antigüedad máxima (Get on Board, 24 h) se guardan solo el título y
la empresa confirmados o editados por el usuario (su dato), el enlace y la fecha; la descripción,
el salario y la ubicación se ven mientras la oferta siga vigente (mismo criterio que JOB-011) y
después la postulación dice "Oferta de <fuente>: contenido retirado según sus términos". El
historial no guarda contenido de la oferta.
- **Feature:** JF-006
- **Test:** `APP_007_source_without_max_age_keeps_full_snapshot` ·
  `APP_007_getonbrd_keeps_only_user_confirmed_title_and_company` ·
  `APP_007_getonbrd_content_shown_while_current_then_notice` · `APP_007_shows_retired_content_notice` (Web) ·
  `APP_007_expiring_source_asks_to_confirm_title_and_company` (Web) ·
  `APP_007_confirmation_shows_api_validation_errors` (Web)

### APP-008 — Una oferta postulada lleva "Postulada (Estado)" en los resultados
Con enlace a la postulación, en esa búsqueda y en las siguientes. En el estado inicial dice solo
"Postulada".
- **Feature:** JF-006
- **Test:** `APP_008_run_results_carry_the_group_application` · `APP_008_card_shows_applied_badge` (Web) ·
  `APP_008_badge_does_not_repeat_the_initial_state` (Web)

### APP-009 — Si la oferta desde la que se postuló cierra, la postulación lo muestra
"La oferta cerró en &lt;fuente&gt; el &lt;fecha&gt;" en la lista y el detalle. Es solo un aviso:
nunca cambia el estado, ni archiva, ni reinicia el reloj de "Sin respuesta" (APP-003/APP-005/
APP-006 siguen intactos).
- **Feature:** JF-010
- **Test:** `APP_009_closed_posting_shows_notice_and_changes_nothing` · `APP_009_shows_closed_notice` (Web) ·
  `APP_009_open_posting_has_no_notice` (Web)
