# Reglas — Perfiles (`PRF`)

Perfiles de búsqueda y su wizard. Autoridad técnica: `docs/architecture.md` §4–6 y ADR-008.
Los tests .NET están en `tests/JobFinder.Modules.Tests/Profiles/` (y `Health/OpenApiDocumentTests.cs`);
los de Angular, junto a cada componente en `src/JobFinder.Web/src/app/profiles/`.

### PRF-001 — Nombre, palabra clave o término de título, y país de residencia son obligatorios
Para guardar un perfil son obligatorios el nombre, al menos una palabra clave o un término de título,
y el país de residencia. Lo demás es opcional, y opcional significa que no filtra.
- **Feature:** JF-004
- **Test:** `PRF_001_profile_requires_name_keyword_or_title_term_and_residence_country` ·
  `PRF_001_wizard_shows_missing_required_fields`

### PRF-002 — Los valores cerrados y los rangos se validan
País de residencia en ISO 3166-1 alfa-2, regiones del vocabulario de `Regions`, fuentes que existen en
el sistema, modalidad y seniority de sus listas, idioma en ISO 639-1, moneda del salario mínimo en ISO
4217 (obligatoria si hay salario mínimo, que debe ser mayor que cero). La ventana de publicación y los
días para "sin respuesta" son enteros mayores que cero; "sin respuesta" vale 21 si no se indica. La
etiqueta del CV es solo texto: JobFinder no guarda el archivo. Los vocabularios cerrados los entrega
la API (`GET /api/profiles/catalog`); el frontend no los copia.
- **Feature:** JF-004
- **Test:** `PRF_002_closed_values_are_validated` · `PRF_002_min_salary_requires_positive_amount_and_currency` ·
  `PRF_002_stale_after_days_defaults_to_21` · `PRF_002_catalog_serves_the_closed_vocabularies` ·
  `PRF_002_wizard_offers_the_countries_and_regions_from_the_api` · `PRF_002_loads_the_catalog_from_the_api_once`

### PRF-003 — Editar crea una versión solo si la definición cambió; una versión nunca se modifica
Guardar sin cambios no crea versión. La comparación es sobre la definición normalizada: espacios en
los extremos, repetidos, mayúsculas de país y moneda, y el orden de las listas de valores cerrados no
cuentan como cambio; las mayúsculas de palabras clave y términos sí.
- **Feature:** JF-004
- **Test:** `PRF_003_update_with_changes_creates_new_version` · `PRF_003_update_without_changes_keeps_version` ·
  `PRF_003_previous_versions_are_unchanged` · `PRF_003_normalization_makes_equivalent_definitions_equal`

### PRF-004 — El nombre no se repite entre los perfiles activos
Sin distinguir mayúsculas ni espacios de los extremos. Un perfil archivado puede compartir nombre con
uno activo. Lo respalda un índice único parcial (`ux_search_profiles_active_name`).
- **Feature:** JF-004
- **Test:** `PRF_004_active_profile_names_are_unique_ignoring_case_and_spaces` · `PRF_004_archived_profile_may_share_name`

### PRF-005 — Un perfil no se elimina: se archiva y se puede desarchivar
Archivado deja de usarse en búsquedas y conserva todas sus versiones. Desarchivar lo vuelve activo,
salvo que su nombre choque con otro activo (409).
- **Feature:** JF-004
- **Test:** `PRF_005_archive_keeps_versions_and_hides_from_active` · `PRF_005_unarchive_fails_when_name_taken` ·
  `PRF_005_lists_active_profiles_and_archives_one` · `PRF_005_reports_name_conflict_when_unarchiving` ·
  `PRF_005_reloads_with_archived_when_asked`

### PRF-006 — Duplicar crea un perfil nuevo desde la versión vigente del original
El perfil nuevo empieza en la versión 1 (el wizard propone el nombre con " (copia)"); el original no
cambia.
- **Feature:** JF-004
- **Test:** `PRF_006_duplicate_prefills_current_version_and_creates_version_1`

### PRF-007 — Las versiones anteriores se consultan en orden, con fecha y campos cambiados
Solo lectura: no se editan ni se restauran.
- **Feature:** JF-004
- **Test:** `PRF_007_versions_list_dates_and_changed_fields` · `PRF_007_shows_versions_newest_first_with_changed_fields`

### PRF-008 — La definición tiene un JSON Schema versionado y lo que no valida se rechaza
El esquema se genera desde `ProfileDefinition` (ADR-008) y se versiona en
`agent/schemas/profile.v1.schema.json`; toda definición guardada valida contra el esquema de su
versión, y una que no valida se rechaza con el campo y el motivo. La API sirve el esquema vigente
(`GET /api/profiles/schema`, en el OpenAPI) y el wizard acepta una definición pre-llenada y puede
abrirse directo en el resumen.
- **Feature:** JF-004
- **Test:** `PRF_008_committed_schema_matches_definition` · `PRF_008_accepted_definitions_validate_against_the_schema` ·
  `PRF_008_schema_closes_the_vocabularies_from_code` · `PRF_008_invalid_definition_is_rejected_with_field_and_reason` ·
  `PRF_008_api_rejects_invalid_definition_with_problem_details` · `PRF_008_schema_endpoint_serves_current_schema` ·
  `PRF_008_schema_endpoint_is_in_openapi` · `PRF_008_keeps_api_field_errors_for_the_wizard` ·
  `PRF_008_wizard_opens_prefilled_on_summary`
