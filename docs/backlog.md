# Backlog

IDs permanentes: un `JF-NNN` o `TD-NNN` asignado nunca se reusa, ni después de cerrado.
El nivel de ceremonia aquí es **propuesto**; `/odd-start` lo confirma con las tres preguntas.

## Trabajo

| ID | Título | Nivel propuesto | Depende de | Estado |
|---|---|---|---|---|
| JF-001 | Esqueleto: solución .NET, Angular, docker-compose, `verify.ps1` operativo | Feature ✔ | — | cerrado (2026-12-06) → [doc](features/JF-001-esqueleto-solucion.md) |
| JF-002 | Contrato de fuentes: `Sources.Abstractions`, clases base, suite de contrato (incluye options tipadas con `ValidateOnStart`) | Contrato ✔ | JF-001 | cerrado (2026-12-06) → [doc](features/JF-002-contrato-fuentes.md) |
| JF-003 | Primeras fuentes: Himalayas, Get on Board, Jobicy, Remotive (vía `/add-source`). `/add-source` ya exige (de JF-002): `SRC_001_…` por fuente, `ApplyLinks.Choose` y, en ATS, `ExternalId` con el tablero | — (`/add-source`) | JF-002 | en curso: las cuatro integradas (2026-12-06): Himalayas, Get on Board, Jobicy, Remotive; falta `/odd-close`. JF-005/JF-006 deben cumplir el refresco y retiro de 24 h de Get on Board (`docs/sources.md`) |
| JF-004 | Perfiles de búsqueda + wizard Angular (versionados; incluye alias de rutas en `tsconfig`) | Feature | JF-001 | pendiente |
| JF-005 | Ejecutar búsqueda: elegibilidad por país/región, puntaje explicable, duplicados, "nuevas"; **contador de límite por fuente persistido** (requisito de JF-002) | Feature | JF-003, JF-004 | pendiente |
| JF-006 | Postulaciones: estados, snapshot, "sin respuesta" a los 21 días, archivar/eliminar | Contrato (datos del usuario) | JF-005 | pendiente |
| JF-007 | Puente al agente: prompt determinista, esquema, inbox/outbox, skill de procesamiento | Contrato (esquema) | JF-005 | pendiente |
| JF-008 | Fuentes ATS (Greenhouse, Lever, Ashby) + lista de empresas por perfil | — (`/add-source`) | JF-003 | pendiente |
| JF-009 | Búsqueda programada diaria + notificación de Windows | Feature | JF-005 | pendiente |
| JF-010 | Lista negra, ocultar ofertas, verificar si la URL sigue viva | Feature | JF-005 | pendiente |
| JF-011 | Dashboard de embudo (postulaciones, respuesta por fuente/perfil/CV) | Feature | JF-006 | pendiente |
| JF-012 | CI en GitHub Actions: correr `scripts/verify.ps1` (con Docker) en cada push/PR | Inline | JF-001 | pendiente |
| JF-013 | Cobertura: `Microsoft.Testing.Extensions.CodeCoverage` (Cobertura) + ReportGenerator; `verify` exige un piso en `Sources` que solo sube; el resto del backend y el frontend (`coverageThresholds` de `ng test`) se miden sin bloquear. Cobertura de código nuevo, con JF-012 (de TD-001) | Inline | JF-002 | pendiente |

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
