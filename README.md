# Selrole

**Selrole** (selector de roles) es un buscador personal de empleo, local: consulta fuentes de empleo gratuitas, filtra y puntúa ofertas
según perfiles de búsqueda, guarda la URL para aplicar y hace seguimiento de postulaciones.
En el código, la solución y la base de datos el proyecto sigue llamándose `JobFinder`.

Cómo se trabaja en este repo (ODD, niveles de ceremonia, invariantes): [`CLAUDE.md`](CLAUDE.md).
Arquitectura: [`docs/architecture.md`](docs/architecture.md) · Decisiones: [`docs/decisions.md`](docs/decisions.md) ·
Backlog: [`docs/backlog.md`](docs/backlog.md).

## Requisitos

- .NET SDK 10.0.301+ · Node 24.23 (`.nvmrc`) · Docker Desktop · PowerShell 7

## Uso diario

```powershell
pwsh scripts/start.ps1      # Postgres + migraciones + API + web, y abre http://localhost:4200
pwsh scripts/backup.ps1     # respaldo en Documentos\Selrole\respaldos (conserva los últimos 30)
pwsh scripts/restore.ps1    # lista los respaldos; con -File <ruta> restaura (respalda antes lo actual)
```

`start.ps1` abre la API y la web en dos ventanas ("Selrole API" y "Selrole web"): para detener
Selrole, ciérralas. Si hay migraciones pendientes, respalda la base antes de aplicarlas. Los
respaldos quedan fuera del repo porque contienen tus postulaciones.

## Arranque manual (desarrollo)

```powershell
docker compose up -d                                   # Postgres en 127.0.0.1:5434
dotnet tool restore
dotnet ef database update --project src/JobFinder.Persistence
dotnet run --project src/JobFinder.Api                 # http://localhost:5080  (Scalar: /scalar)

cd src/JobFinder.Web
npm ci
npm start                                              # http://localhost:4200
```

## Verificación

```powershell
pwsh scripts/verify.ps1          # todo; exit 0 OK · 1 violación · 2 no pude verificar
pwsh scripts/verify.ps1 -Fast    # sin tests de integración (no necesita Docker)
```
