# JobFinder — Contexto y flujo de trabajo (ODD)

Herramienta **personal y local** para encontrar empleo: consulta fuentes de empleo gratuitas,
filtra y puntúa las ofertas según perfiles de búsqueda, guarda la URL para aplicar, hace
seguimiento de postulaciones y prepara prompts deterministas para que un agente (Claude Code)
haga el análisis probabilista **sin costo de API**.

Idioma: **español** para docs, mensajes al usuario y contenido generado. Los `SKILL.md` están en
inglés porque los lee el agente. Código e identificadores en inglés.

---

## Mapa del repositorio

```
CLAUDE.md                 ← este archivo: flujo operativo + invariantes
docs/
  architecture.md         ← AUTORIDAD técnica: módulos, puertos/adaptadores, convenciones, tests
  decisions.md            ← ADRs (ADR-NNN): el porqué. Supersesión explícita
  sources.md              ← catálogo de fuentes: endpoint, campo de apply, términos, límites
  backlog.md              ← trabajo (JF-NNN) y deuda (TD-NNN)
  rules/<módulo>.md       ← reglas con ID permanente (SRC-, PRF-, JOB-, APP-, AGT-)
  features/JF-NNN-*.md    ← un documento por feature (nivel Feature o Contrato)
  templates/feature.md
scripts/verify.ps1        ← gate único: exit 0 OK · 1 violación · 2 no pude verificar
src/  tests/  agent/      ← ver docs/architecture.md
.claude/skills/           ← skills del flujo ODD
```

---

## Metodología: ODD ligero (Organic-Driven Development)

**La ceremonia escala con lo que el trabajo necesita; las invariantes nunca.** El porqué y lo
que se tomó/descartó de SVP está en `docs/decisions.md` → ADR-001.

### Nivel de ceremonia

Se asigna con tres preguntas, **nunca por cantidad de archivos**:
1. **Entendimiento** — ¿se puede describir con precisión sin investigar?
2. **Riesgo** — ¿qué rompe si sale mal? (contrato de conectores, esquema del agente, datos de
   postulaciones, términos de una fuente, migración destructiva… o nada más allá del cambio)
3. **Resumibilidad** — ¿se retoma mañana solo con el diff?

**Ante la duda se sube de nivel, nunca se baja.**

| Nivel | Cuándo | Camino |
|---|---|---|
| **Explorar** | Preguntas, análisis, revisión | Solo lectura. Sin artefactos |
| **Inline** | Entendido, riesgo acotado, resumible desde el diff | Implementar con tests → `/odd-verify`. Sin documento |
| **Feature** | Requiere investigar, decidir o varias sesiones | `/odd-start` → `/odd-build` → `/odd-verify` → `/odd-close` sobre `docs/features/JF-NNN-*.md` |
| **Contrato** | Toca un contrato o datos del usuario (ver Riesgo) | Igual que Feature + ADR (`/odd-adr`) + revisión independiente en `/odd-verify` |

Agregar una **fuente nueva** que cabe en el contrato existente tiene su propio camino:
`/add-source <nombre>`. Si la fuente obliga a cambiar el contrato, es nivel **Contrato**.

### Invariantes (aplican en todos los niveles)

- **IDs permanentes.** `JF-NNN`, `ADR-NNN`, `TD-NNN` y las reglas (`SRC-001`, `PRF-003`…) nunca
  se renumeran ni reusan. Una regla obsoleta se marca `[DEPRECATED] YYYY-MM-DD → <sucesora>` y la
  nueva declara `Supersedes:`. Igual para ADRs. La supersesión es explícita en ambos sentidos.
- **Trazabilidad regla → test.** Todo test que prueba una regla lleva su ID en el nombre:
  `SRC_004_apply_url_prefers_direct_ats`.
- **El documento de feature se cita, no se parafrasea.** Cualquier paso posterior apunta a él.
- **`scripts/verify.ps1` en verde** (exit 0) antes de todo commit. Exit 2 nunca es un "pasa".
- **Todo conector pasa la suite de contrato** con fixtures reales grabados.
- **Se respetan los términos de cada fuente** (atribución, límite de llamadas, uso permitido),
  declarados en `docs/sources.md` y en el `SourceDescriptor`. Nada de scraping contra ToS.
- **Los datos de postulaciones nunca se borran solos.** El sistema marca ("sin respuesta");
  archivar o eliminar es siempre una acción explícita del usuario.
- **Sin secretos en el repo.** Keys (Adzuna, JSearch…) van en `dotnet user-secrets`.
- **Lo probabilista queda encerrado entre dos pasos deterministas:** prompt generado
  reproducible → agente → salida validada contra esquema JSON. Lo que no valida, se rechaza.

---

## Stack (resumen — el detalle manda en `docs/architecture.md`)

- **Backend:** .NET 10, Minimal API, monolito modular; puertos y adaptadores **solo en los bordes**
  (fuentes de empleo y puente al agente). EF Core + PostgreSQL (Docker Compose local).
- **Frontend:** Angular 22 (standalone, zoneless, signals, SignalStore), Angular Material + Tailwind 4,
  cliente HTTP generado desde OpenAPI con ng-openapi-gen.
- **Tests:** xUnit v3 sobre Microsoft.Testing.Platform, AwesomeAssertions, suite de contrato de
  conectores con fixtures, Testcontainers para Postgres; Vitest en el frontend.
- **Entorno:** Windows 11, PowerShell 7, Docker Desktop. Solo local.

---

## Reglas del agente

- **Nunca `git commit`, `git push` ni PR sin confirmación explícita del usuario.**
- **Nunca encadenar skills solo:** cada skill termina recomendando el siguiente y se detiene.
- Si la spec (documento de feature, reglas, ADR) está mal o incompleta: **parar y enmendarla**
  (`/odd-adr` o la sección *Enmiendas* del documento), nunca implementar contra una spec que se
  sabe incorrecta.
- No inventar comportamiento ante ambigüedad: preguntar, una pregunta a la vez.
- Llamadas a APIs de empleo en desarrollo: **una** llamada para grabar fixture; los tests nunca
  llaman a la red.
