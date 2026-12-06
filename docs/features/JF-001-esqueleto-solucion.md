# JF-001 — Esqueleto de la solución

- **Nivel:** Feature — entendido y de riesgo acotado (no toca contratos ni datos), pero abarca varias piezas (.NET, Angular, Docker, codegen, gate) y probablemente más de una sesión.
- **Estado:** Cerrado (2026-12-06)
- **Fecha:** 2026-12-05
- **Módulos:** Api, Persistence, Sources, Web (solo estructura; sin lógica de negocio)
- **ADRs:** ADR-006 (aplica además ADR-002, ADR-003, ADR-005 existentes)

---

## 1. Qué se pidió

### Problema
No existe código: hace falta la base sobre la que se construyen todas las features, con el gate
`verify` funcionando de verdad.

### Comportamiento esperado
- Clonar el repo, levantar Postgres con un comando, correr la API y la web, y ver ambas conectadas.
- `pwsh scripts/verify.ps1` compila y prueba backend y frontend, y verifica que el cliente
  OpenAPI generado está al día.
- Versiones **fijadas** y **buenas prácticas** aplicadas desde el inicio (pedido explícito del
  usuario, 2026-12-05).
- UI con **PrimeNG + Tailwind** (confirmado por el usuario).

### Reglas
Sin reglas de negocio: es estructura. Lo verificable son los criterios de aceptación.

### Criterios de aceptación
- [ ] `docker compose up -d` levanta Postgres con healthcheck en verde.
- [ ] `dotnet run --project src/JobFinder.Api` responde `GET /health` → 200 con estado de la BD.
- [ ] La API expone `/openapi/v1.json` y, solo en Development, la UI de Scalar.
- [ ] La web (`npm start`) llama a `/health` usando el **cliente generado** y muestra el estado.
- [ ] La solución tiene los 7 proyectos de `docs/architecture.md` §1 con las dependencias
      permitidas, y un test de arquitectura falla si `Modules` referencia `Sources`.
- [ ] Primera migración EF (vacía o con tabla mínima) aplicada contra el Postgres de Docker.
- [ ] `pwsh scripts/verify.ps1` → exit 0 con backend, frontend, cliente OpenAPI y secretos en OK.
- [ ] Con Docker apagado, `verify` (sin `-Fast`) → exit 2, nunca 0.
- [ ] Versiones fijadas exactas (ver §2 *Versiones*), lockfiles versionados.

### Fuera de alcance
- Lógica de cualquier módulo (perfiles, búsqueda, postulaciones, agente).
- `Sources.Abstractions` con contenido: solo el proyecto vacío; el contrato es JF-002.
- CI en GitHub Actions (se propone como ítem nuevo de backlog al cerrar).
- Autenticación (uso local, un solo usuario).

### Dudas abiertas
—

---

## 2. Diseño

### Enfoque
Solución .NET 10 LTS con Central Package Management y reglas de compilación compartidas, Angular 22
standalone/zoneless con PrimeNG y Tailwind 4, Postgres en Docker. El contrato HTTP sale del código
(ADR-005) y el cliente Angular se genera con **ng-openapi-gen** (el mismo de SVP-WEB, ya conocido)
desde un `openapi.json` exportado en build. `verify.ps1` regenera el cliente y falla si cambia.

### Versiones (consultadas en NuGet / npm / Docker Hub el 2026-12-05)

| Pieza | Versión | Nota |
|---|---|---|
| .NET SDK | 10.0.301 (`global.json`, `rollForward: latestFeature`) | LTS. .NET 11 (STS) existe; no se adopta |
| ASP.NET Core / EF Core / OpenApi / Mvc.Testing | 10.0.15 | runtime 10.0.15 instalado |
| Npgsql.EntityFrameworkCore.PostgreSQL | 10.0.4 | |
| Microsoft.Extensions.Http.Resilience | 10.11.1 | se usa desde JF-002 |
| FluentValidation.DependencyInjectionExtensions | 12.2.0 | |
| Scalar.AspNetCore | 3.4.3 | solo Development |
| xunit.v3 / xunit.runner.visualstudio | 4.0.4 / 4.0.2 | |
| Microsoft.NET.Test.Sdk | 18.12.0 | |
| AwesomeAssertions | 9.6.0 | fork Apache-2.0 de FluentAssertions (v8 cambió a licencia comercial) |
| Testcontainers.PostgreSql | 4.17.0 | |
| PostgreSQL (imagen) | `postgres:18.7-alpine` | misma etiqueta en compose y Testcontainers |
| Node | 24 LTS (`engines` + `.nvmrc`) | instalado v24.13.1 |
| Angular / CLI | 22.3.x (exacta al generar) | |
| PrimeNG / @primeuix/themes | 22.1.6 / 3.1.1 | peer `@angular/core ^22.1.0` ✔ |
| Tailwind CSS / tailwindcss-primeui | 4.3.5 / 0.6.1 | |
| @ngrx/signals | 22.0.1 | |
| ng-openapi-gen | 1.1.0 | |
| Vitest | el que trae el builder de Angular 22 | |

Paquetes NuGet con versión **exacta** en `Directory.Packages.props`; npm con `save-exact=true` y
`package-lock.json` versionado; NuGet con `packages.lock.json` (`RestorePackagesWithLockFile`).

### Buenas prácticas aplicadas
- **.NET:** `Directory.Build.props` con `Nullable`, `ImplicitUsings`, `TreatWarningsAsErrors`,
  `AnalysisLevel=latest-recommended`, `EnforceCodeStyleInBuild`, `Deterministic`;
  `.editorconfig` compartido; `ProblemDetails` global; health checks con chequeo de Npgsql;
  logging estructurado por defecto; configuración tipada con `ValidateOnStart`.
- **Angular:** `strict` + `strictTemplates`, zoneless, `ChangeDetectionStrategy.OnPush` por
  defecto en schematics, angular-eslint + Prettier, alias de rutas, proxy de desarrollo a la API
  (sin CORS abierto), tema PrimeNG vía `@primeuix/themes` + `tailwindcss-primeui`.
- **Repo:** `.gitattributes` (normaliza fin de línea; `*.ps1`/`*.sh` explícitos), `.editorconfig`,
  `.env.example` (el `.env` real está ignorado), puerto de Postgres en el host **5434** para no
  chocar con instancias locales existentes.
- **Tests:** proyecto `JobFinder.Architecture.Tests` (reflexión sobre referencias de ensamblados)
  además de los dos de `architecture.md` §1; los tests de integración llevan
  `[Trait("Category","Integration")]` para que `-Fast` los excluya.

### Tomado de SVP y svp-web (revisados el 2026-12-05)

Backend (`SVP/SVP/Directory.*.props`, `.gitattributes`, `.editorconfig`):
- **Central Package Management** como en SVP, con la convención de **comentar el porqué** de cada
  versión fijada que no sea "la última" (advisory, compatibilidad, licencia).
- **NuGetAudit como error** (`WarningsAsErrors` NU1901–NU1904, SVP-76): un advisory nuevo rompe el
  restore en vez de perderse en el log.
- `GenerateDocumentationFile` + `NoWarn 1591`: los comentarios XML alimentan el OpenAPI.
- `Directory.Build.props` **no inyecta paquetes por nombre de proyecto** (en SVP eso metió
  dependencias en 16 proyectos que no las usaban, TD-085): solo los analizadores son globales; cada
  `.csproj` declara lo suyo.
- Diferencia deliberada: SVP tiene `TreatWarningsAsErrors=false` por ser brownfield; aquí es
  greenfield, así que arranca en `true`.
- `.gitattributes` basado en el de SVP (SVP-83): `* text=auto`, LF explícito en `*.json`,
  `*.yaml`, `*.sh`, `*.sql`, `Dockerfile` y salida de codegen — sin esto el chequeo de drift del
  cliente generado depende del `core.autocrlf` de cada máquina. `.editorconfig` partiendo del de SVP.

Frontend (svp-web):
- **ng-openapi-gen** con la misma configuración (`codegen/api.json`: `services: true`,
  `enumStyle: alias`, `removeStaleFiles`, sin índices ni módulo), salida en
  `src/app/api/generated/`, excluida de lint y de cobertura; script `generate.mjs` que invoca el
  binario directo (no `npx`) y el chequeo de **imports sin resolver** en lo generado (bug real de
  SVP-145 que el drift check no detectaba).
- `vitest.config.ts` con timeouts holgados y cobertura excluyendo lo generado (umbrales 60/60/60/50).
- ESLint flat config: `@eslint/js` + `typescript-eslint` + `angular-eslint` incluyendo
  `templateAccessibility`. Diferencia: aquí **todo en `error` desde el día uno** (svp-web usa un
  trinquete de warnings por ser brownfield).
- Prettier `printWidth: 100`, `singleQuote`, parser `angular` para HTML; `packageManager` fijado.
- `providePrimeNG` con preset propio, `cssLayer` en orden `tailwind-base, primeng,
  tailwind-utilities` y `ripple: false` (parpadeo en cierre de overlays, PrimeNG #19390).
- Diferencia: svp-web usa rangos `^`; aquí versiones **exactas**.
- No se toma: guard de dev-session, i18n, auth/MSAL (uso local, un usuario, español).

### Superficie
| Método | Ruta | Propósito |
|---|---|---|
| GET | `/health` | Estado de la API y de Postgres |
| GET | `/openapi/v1.json` | Contrato (fuente del cliente generado) |
| GET | `/scalar` | UI de la API (solo Development) |

### Datos
DbContext `JobFinderDbContext` sin entidades de negocio; migración inicial `Initial` (no
destructiva). Cadena de conexión en `appsettings.Development.json` apuntando al `.env` de compose
(usuario/clave locales de desarrollo, no secretos reales).

### Plan de tests
| Criterio | Test |
|---|---|
| Dependencias entre proyectos | `Architecture_modules_do_not_reference_concrete_sources` |
| Dependencias entre proyectos | `Architecture_sources_abstractions_has_no_project_references` |
| `/health` 200 con BD arriba | `Health_returns_healthy_when_database_is_up` (Integration, Testcontainers) |
| OpenAPI expone `/health` | `OpenApi_document_contains_health_endpoint` |
| Web muestra el estado | `app.spec.ts` — renderiza el estado devuelto por el cliente generado (mock) |
| Gate honesto | manual: `verify` con Docker apagado → exit 2 (se registra en la bitácora) |

### Riesgos
- `TreatWarningsAsErrors` con analizadores nuevos puede frenar al inicio: se ajusta por regla en
  `.editorconfig`, nunca se apaga globalmente.
- Angular 22.3 es reciente (2026-11-18); si aparece un bug, se fija el parche anterior.
- `docs/architecture.md` dice `PostgreSQL 17` y no nombra la herramienta de codegen: se actualiza
  en esta feature (§5 → 18, §6 → ng-openapi-gen) como enmienda de documentación, sin ADR (no
  cambia ninguna decisión, solo la concreta).

---

## 3. Bitácora de construcción

### 2026-12-05
- Hecho: solución `JobFinder.slnx` con los 5 proyectos de `src/` y 3 de `tests/`; CPM con versiones
  exactas y lockfiles; `Directory.Build.props` (warnings como error, NuGetAudit, XML docs);
  `.gitattributes`/`.editorconfig`; `docker-compose.yml` (Postgres 18.7 en 127.0.0.1:5434);
  `GET /health` tipado + OpenAPI exportado en build a `openapi/jobfinder-api.json` + Scalar en
  Development; `JobFinderDbContext` y migración `Initial` (vacía) aplicada; Angular 22.3 zoneless con
  Angular Material + Tailwind 4, SignalStore, cliente ng-openapi-gen con drift check e imports
  verificados, ESLint (0 warnings), Prettier, Vitest; `verify.ps1` completo; README.
- Tests:
  - `Architecture_modules_do_not_reference_concrete_sources` — pass (RED comprobado inyectando la
    referencia prohibida: falla con mensaje claro).
  - `Architecture_sources_abstractions_has_no_project_references` — pass.
  - `OpenApi_document_contains_health_endpoint` — pass (RED previo: 404).
  - `Health_returns_healthy_when_database_is_up` (Integration, Testcontainers) — pass (RED previo: 404).
  - `Health_returns_503_when_database_is_down` — pass (RED previo: 404). Agregado, ver enmienda.
  - `app.spec.ts`: 3 casos (estado OK, 503, API inalcanzable) — pass (RED previo: elementos ausentes).
  - Drift check: editar a mano un archivo generado → `api-check` exit 1; restaurado → exit 0.
- verify:
  - `pwsh scripts/verify.ps1` → exit 0 (5 tests backend incl. integración, 3 frontend).
  - `DOCKER_HOST=tcp://127.0.0.1:1 pwsh scripts/verify.ps1 -Scope backend` → exit 2 (criterio
    "Docker apagado"; simulado con daemon inalcanzable para no detener Docker Desktop del usuario).
  - `pwsh scripts/verify.ps1 -Fast -Scope backend` → exit 0.
- E2E manual: API `GET /health` → 200 `Healthy/Healthy`; web en `:4200` por proxy muestra ambos
  estados; consola del navegador sin errores ni warnings.
- Falta / retomar en: ADR-006 (Angular Material en lugar de PrimeNG) con `/odd-adr` antes de
  `/odd-close`; luego `/odd-verify JF-001`.

---

## 4. Enmiendas

### 2026-12-05 — UI: Angular Material en lugar de PrimeNG (secciones: 1, 2)
PrimeNG 22 dejó de ser MIT: se publica bajo la "PrimeUI License" de PrimeTek, exige license key y,
sin ella, muestra un aviso "Invalid PrimeUI License" en todas las páginas (comprobado en la app).
La Community License es gratuita para el usuario pero requiere registro, renovación anual y una key
que viaja en el bundle (problema en un repo público). Decisión del usuario: **Angular Material
22.3.2 (MIT) + Tailwind 4**. Reemplaza en §1 "UI con PrimeNG + Tailwind" y en §2 las filas de
PrimeNG / `@primeuix/themes` / `tailwindcss-primeui` y la práctica de `providePrimeNG`/`cssLayer`.
Efecto colateral: el bundle inicial bajó de 514 kB a 276 kB (dentro del presupuesto por defecto).
**ADR requerido:** ADR-006 antes del cierre. → Registrado en **ADR-006** (`docs/decisions.md`).
Precisión: PrimeNG hasta 21.x community sigue siendo MIT; el cambio de licencia empieza en la 22.

### 2026-12-05 — Node 24.23.0 (sección 2)
Angular CLI 22.x exige Node `^24.15.0`; el equipo tenía 24.13.1. Con autorización del usuario se
instaló y activó 24.23.0 con nvm-windows. `.nvmrc` y `engines` fijan `^24.23.0`.

### 2026-12-05 — Runner de tests: Microsoft.Testing.Platform (sección 2)
xUnit v3 4.x sobre el SDK de .NET 10 ya no soporta el modo VSTest de `dotnet test`. Se activa MTP en
`global.json` y se retiran `Microsoft.NET.Test.Sdk`, `xunit.runner.visualstudio` y
`coverlet.collector` (este último es solo VSTest). La cobertura del backend queda pendiente.

### 2026-12-05 — Postgres local sin contraseña (sección 2, Datos)
`POSTGRES_HOST_AUTH_METHOD=trust` escuchando solo en `127.0.0.1`: así no existe ninguna contraseña en
archivos versionados (la sección 2 asumía usuario/clave en `.env`). No hay `.env.example`.

### 2026-12-05 — Tests adicionales y ajustes menores (sección 2, Plan de tests)
- `Health_returns_503_when_database_is_down` (sin Docker) y dos casos más en `app.spec.ts` (503 e
  inalcanzable): el endpoint tiene dos respuestas en su contrato y ambas quedan probadas.
- `CA1707` desactivado solo en `tests/` (`.editorconfig`): choca con la convención de nombrar tests
  con el ID de la regla.
- Paquete web en `"type": "module"` (Vite avisaba por ESM cargado como CommonJS).

### 2026-12-05 — Prácticas diferidas: options tipadas y alias de rutas (sección 2)
Detectado en `/odd-verify`. Dos prácticas de §2 *Buenas prácticas* no se implementan en JF-001
porque todavía no hay nada que las use:
- **Configuración tipada con `ValidateOnStart`:** hoy solo existe la cadena de conexión, que ya
  falla al arrancar si falta. Se aplica en JF-002, con la primera configuración real (fuentes, keys).
- **Alias de rutas en Angular (`paths` en `tsconfig`):** la web tiene un solo nivel de carpetas. Se
  agrega cuando aparezcan features con imports cruzados (JF-004).

---

## 5. Cierre

- **Implementado:**
  - Solución `JobFinder.slnx` (5 proyectos en `src/`, 3 en `tests/`) con Central Package
    Management, versiones exactas, lockfiles, NuGetAudit como error y warnings como error.
  - API Minimal: `GET /health` → 200 con Postgres arriba, 503 sin él; OpenAPI exportado en cada
    build a `openapi/jobfinder-api.json`; Scalar solo en Development.
  - Postgres 18.7 en Docker Compose (`127.0.0.1:5434`, sin contraseña) y migración `Initial`
    aplicada.
  - Web Angular 22 zoneless con Angular Material + Tailwind 4 (ADR-006), SignalStore y cliente
    generado con ng-openapi-gen; muestra el estado de la API y de la BD.
  - `scripts/verify.ps1` con backend, frontend, drift del cliente OpenAPI y escaneo de secretos;
    exit 0 / 1 / 2.
- **Verificado:** (sin reglas de negocio; se verifican los criterios de aceptación)
  - `Architecture_modules_do_not_reference_concrete_sources` — pasa (y falla con una referencia
    prohibida introducida a propósito).
  - `Architecture_sources_abstractions_has_no_project_references` — pasa.
  - `Health_returns_healthy_when_database_is_up` (Integration, Testcontainers) — pasa.
  - `Health_returns_503_when_database_is_down` — pasa.
  - `OpenApi_document_contains_health_endpoint` — pasa.
  - `app.spec.ts`: estado Healthy, 503 Unhealthy y API inalcanzable — pasan.
  - Drift del cliente generado: una edición a mano da exit 1.
  - `pwsh scripts/verify.ps1` → exit 0 (2026-12-05, `/odd-verify`); con Docker inalcanzable → exit 2.
  - E2E manual: web por proxy muestra API y BD en *Healthy*, consola sin errores.
- **Pendiente:**
  - Cobertura de código del backend sin medir tras pasar a Microsoft.Testing.Platform → **TD-001**.
  - `verify` no corre en CI → **JF-012**.
  - Reevaluar .NET 11 (hoy STS) cuando se acerque .NET 12 LTS o madure el ecosistema → **TD-002**.
  - Configuración tipada con `ValidateOnStart` → en **JF-002** (enmienda del 2026-12-05).
  - Alias de rutas en Angular → en **JF-004** (enmienda del 2026-12-05).
