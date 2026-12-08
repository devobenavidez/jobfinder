# Backlog

IDs permanentes: un `JF-NNN` o `TD-NNN` asignado nunca se reusa, ni después de cerrado.
El nivel de ceremonia aquí es **propuesto**; `/odd-start` lo confirma con las tres preguntas.

## Trabajo

| ID | Título | Nivel propuesto | Depende de | Estado |
|---|---|---|---|---|
| JF-001 | Esqueleto: solución .NET, Angular, docker-compose, `verify.ps1` operativo | Feature ✔ | — | cerrado (2026-12-06) → [doc](features/JF-001-esqueleto-solucion.md) |
| JF-002 | Contrato de fuentes: `Sources.Abstractions`, clases base, suite de contrato (incluye options tipadas con `ValidateOnStart`) | Contrato ✔ | JF-001 | cerrado (2026-12-06) → [doc](features/JF-002-contrato-fuentes.md) |
| JF-003 | Primeras fuentes: Himalayas, Get on Board, Jobicy, Remotive (vía `/add-source`). `/add-source` ya exige (de JF-002): `SRC_001_…` por fuente, `ApplyLinks.Choose` y, en ATS, `ExternalId` con el tablero | Inline ✔ (`/add-source`) | JF-002 | cerrado (2026-12-06): 4 adaptadores con fixtures reales y suite de contrato (914ea7b, fcba98a, e1bc5f9, 15900e8); términos de cada fuente en `docs/sources.md`; pendientes en TD-006…TD-008 |
| JF-004 | Perfiles de búsqueda + wizard Angular (versionados; incluye alias de rutas en `tsconfig`). **Diseño previsto para JF-014:** el perfil se define con un **JSON Schema** como fuente de verdad (con `schemaVersion`), y el wizard acepta un estado pre-llenado y puede abrirse directo en el paso de resumen | Feature ✔ | JF-001 | cerrado (2026-12-06) → [doc](features/JF-004-perfiles-busqueda-wizard.md) |
| JF-005 | Ejecutar búsqueda: elegibilidad por país/región, puntaje explicable, duplicados, "nuevas"; **contador de límite por fuente persistido** (requisito de JF-002). **Límites y fallas (acordado al cerrar JF-003):** caché de la última respuesta buena por fuente, que evita la llamada si es reciente; si la fuente está limitada o caída, la búsqueda sigue con las demás y usa su última respuesta guardada marcada con su antigüedad; el resultado informa el estado de cada fuente (consultada / limitada hasta X con datos de Y / falló). Por fuente: caché de Get on Board válido solo < 24 h y retiro en 24 h de lo que su API ya no devuelve; Remotive devuelve toda la categoría de software, así que el filtro por palabra clave es local; Jobicy marca las cerradas con `/api/jobs/status` (pasa a JF-010) | Contrato ✔ (términos de Get on Board y contrato de fuentes) | JF-003, JF-004 | cerrado (2026-12-07) → [doc](features/JF-005-ejecutar-busqueda.md) |
| JF-006 | Postulaciones: estados, snapshot, "sin respuesta" a los 21 días, archivar/eliminar. ADR: cómo convive el snapshot de una postulación con el retiro en 24 h que exige Get on Board (T&C §7.1 d) | Contrato ✔ (datos del usuario y términos de Get on Board) | JF-005 | cerrado (2026-12-07) → [doc](features/JF-006-postulaciones.md) |
| JF-007 | Puente al agente: prompt determinista, esquema, inbox/outbox, skill de procesamiento | Contrato (esquema) | JF-005 | pendiente |
| JF-008 | Fuentes ATS (Greenhouse, Lever, Ashby) + lista de empresas por perfil | — (`/add-source`) | JF-003 | pendiente |
| JF-009 | Búsqueda programada diaria + notificación de Windows | Feature | JF-005 | pendiente |
| JF-010 | Lista negra, ocultar ofertas, verificar si la URL sigue viva (incluye marcar las cerradas de Jobicy con `/api/jobs/status`, de JF-005). Absorbe TD-012 | Contrato ✔ (términos de las fuentes y contrato `Sources.Abstractions`) | JF-005 | cerrado (2026-12-08) → [doc](features/JF-010-ocultar-bloquear-cerradas.md) |
| JF-011 | Dashboard de embudo (postulaciones, respuesta por fuente/perfil/CV) | Feature | JF-006 | pendiente |
| JF-012 | CI en GitHub Actions: correr `scripts/verify.ps1` (con Docker) en cada push/PR | Inline | JF-001 | pendiente |
| JF-013 | Cobertura: `Microsoft.Testing.Extensions.CodeCoverage` (Cobertura) + ReportGenerator; `verify` exige un piso en `Sources` que solo sube; el resto del backend y el frontend (`coverageThresholds` de `ng test`) se miden sin bloquear. Cobertura de código nuevo, con JF-012 (de TD-001) | Inline | JF-002 | pendiente |
| JF-014 | Perfil desde CV vía agente (aparte del wizard): la app genera un prompt determinista con el JSON Schema del perfil y los vocabularios cerrados; el usuario se lo da a su agente local junto con la ruta del CV (el CV no pasa por JobFinder); el agente escribe un JSON; la app lo carga o pega, **lo valida contra el esquema** (rechaza con errores claros) y **pre-llena el wizard en el paso de resumen** para revisar y guardar. Lo que el CV no dice (salario, residencia, fuentes, modalidad) queda en `null` y el wizard lo pregunta; opcional: evidencia del CV por campo. Incluye exportar un perfil al mismo formato | Contrato (esquema que consume un agente) | JF-004 | pendiente |

## Deuda

Una fila por deuda. En cada `/odd-close` se revisan las 3 más antiguas: se mantiene, se descarta
(con motivo) o se cierra. El ID no se reusa.

| ID | Deuda | Origen | Registrada | Estado |
|---|---|---|---|---|
| TD-001 | Cobertura del backend sin medir: `coverlet.collector` es solo VSTest; evaluar `Microsoft.Testing.Extensions.CodeCoverage` e integrarlo en `verify` | JF-001 | 2026-12-06 | cerrada (2026-12-06): pasa a JF-013 con piso que solo sube (práctica habitual: no un mínimo global fijo) |
| TD-002 | Reevaluar el salto de .NET 10 LTS a .NET 11 (STS) hacia 2027-02, según soporte de paquetes | JF-001 | 2026-12-06 | abierta |
| TD-003 | Revisar con los fixtures reales los límites aceptados de `HtmlText` y de la suite (SRC-005): etiqueta escapada visible en HTML mixto, `<b and c>` perdido, mención con guion perdida si el elemento se cierra en otro lugar, falso positivo con espacios colapsados | JF-002 | 2026-12-06 | descartada (2026-12-06): el falso positivo de la suite se arregló en el cierre; los otros tres son ambigüedades del texto, quedan como límites aceptados en `docs/rules/sources.md` y se reabren si un fixture real los muestra |
| TD-004 | `SourceDescriptor.SettingsType` como `Type?` acopla el contrato a reflexión; revisarlo cuando el wizard lo use (cambiarlo es nivel Contrato) | JF-002 | 2026-12-06 | abierta |
| TD-005 | Un solo cliente HTTP comparte timeouts entre fuentes; pasar a clientes por fuente si alguna lo necesita | JF-002 | 2026-12-06 | abierta |
| TD-006 | Cada fuente pide solo la primera página (Himalayas 20, Get on Board 50, Jobicy 100 ofertas); paginar si JF-005 muestra que se pierden ofertas relevantes | JF-003 | 2026-12-06 | abierta |
| TD-007 | Límites estimados sin cifra publicada: Himalayas y Get on Board a 30/hora. Himalayas anuncia el acceso sin key como temporal ("durante la migración"): si lo cierra, key gratis en `dotnet user-secrets` (60/min, 10.000/día) | JF-003 | 2026-12-06 | abierta |
| TD-008 | Los Terms of Use del sitio de Remotive prohíben el acceso automatizado "sin permiso escrito" sin aclarar si incluye la API pública; se tomó la API documentada como permiso. Confirmar con Remotive o desactivar la fuente si lo objetan | JF-003 | 2026-12-06 | abierta |
| TD-009 | Sin prueba de humo end-to-end en navegador: en la revisión visual de JF-004 aparecieron seis errores que jsdom no ve (resumen congelado, locale, stepper, contraste, colores de Material). Agregar un smoke test con Playwright (crear un perfil con el wizard, ver el detalle) fuera de `verify -Fast` | JF-004 | 2026-12-06 | abierta |
| TD-010 | Anotar en ADR-009 que `posting_identities` guarda un sha256 de `fuente\|id`: seudoniza (el id de Get on Board se puede adivinar), no anonimiza; se acepta por ser local y sin texto de la oferta | JF-005 | 2026-12-07 | cerrada (2026-12-07, ADR-010) |
| TD-011 | La búsqueda no muestra progreso por fuente mientras corre (solo "Buscando…"); el documento de JF-005 lo pedía | JF-005 | 2026-12-07 | abierta |
| TD-012 | Decidir si un término de título genérico ("developer", "engineer") basta para pasar JOB-005: en la búsqueda real entraron ofertas sin las palabras clave, al final de la lista | JF-005 | 2026-12-07 | absorbida en JF-010 (JOB-015) |
| TD-013 | Las pantallas de JF-006 (lista, detalle, formulario, botón y confirmación en resultados) solo se probaron en jsdom: falta la revisión visual en el navegador (ver TD-009) | JF-006 | 2026-12-07 | cerrada (2026-12-07, revisión en Chrome; 4 correcciones en la Bitácora de JF-006) |
| TD-014 | El 409 `application-exists` lleva `applicationId` como extensión de ProblemDetails que el OpenAPI no tipa: la web lo lee a mano (`applications.store.ts`) | JF-006 | 2026-12-07 | abierta |
| TD-015 | Mejoras de diseño de Postulaciones vistas en la revisión visual: una descripción larga deja estado y notas muy abajo (plegarla o subir las acciones); los filtros y el perfil usan `<select>` nativo y el resto Material; todas las insignias de estado tienen el mismo color; en un estado final sobra "('Sin respuesta' a los N)"; el detalle no avisa que el contenido de Get on Board se retira a las 24 h | JF-006 | 2026-12-07 | abierta |
| TD-016 | `ClosureReason` persiste como `character varying(20)` sin check-constraint en `job_postings.closed_by`: si una migración futura renombra un valor del enum, las filas viejas fallarían al materializar. Agregar check-constraint o pasar a un enum de Postgres | JF-010 | 2026-12-08 | abierta |
| TD-017 | Revisión visual en el navegador de las pantallas de JF-010: botones "Ocultar" y "Bloquear empresa" en resultados, página `/hidden`, marcas en ejecuciones anteriores, aviso de oferta cerrada en Postulaciones (ver TD-009) | JF-010 | 2026-12-08 | abierta |
