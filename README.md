# Selrole

**Selrole** (selector de roles) es un buscador personal de empleo, local: consulta fuentes de empleo gratuitas, filtra y puntúa ofertas
según perfiles de búsqueda, guarda la URL para aplicar y hace seguimiento de postulaciones.
En el código, la solución y la base de datos el proyecto sigue llamándose `JobFinder`.

Cómo se trabaja en este repo (ODD, niveles de ceremonia, invariantes): [`CLAUDE.md`](CLAUDE.md).
Arquitectura: [`docs/architecture.md`](docs/architecture.md) · Decisiones: [`docs/decisions.md`](docs/decisions.md) ·
Backlog: [`docs/backlog.md`](docs/backlog.md).

Todo corre en tu máquina: la base de datos, la API y la web escuchan solo en `localhost`, y tus
perfiles, búsquedas y postulaciones nunca salen de tu equipo (salvo las consultas a las fuentes de
empleo). No hay cuenta, servidor ni nube.

## Requisitos

Probado en **Windows 11**. Los scripts usan PowerShell 7 y abren ventanas propias, así que hoy el
arranque rápido es solo para Windows.

| Herramienta | Versión | Descarga |
|---|---|---|
| Docker Desktop | reciente | <https://www.docker.com/products/docker-desktop/> |
| .NET SDK | 10.0.301 o superior (`global.json`) | <https://dotnet.microsoft.com/download/dotnet/10.0> |
| Node.js | 24.23 o superior (`.nvmrc`) | <https://nodejs.org/> |
| PowerShell | 7+ | `winget install Microsoft.PowerShell` |
| Git | cualquiera | <https://git-scm.com/> |

**No necesitas API keys.** Las fuentes integradas (Remotive, Himalayas, Jobicy y Get on Board) son
gratuitas y funcionan sin registro.

## Puesta en marcha rápida

```powershell
git clone https://github.com/devobenavidez/jobfinder.git
cd jobfinder
pwsh scripts/start.ps1
```

Con Docker Desktop abierto, `start.ps1` hace todo lo demás y al final abre
<http://localhost:4200>. La primera vez tarda unos minutos porque:

1. descarga la imagen de Postgres y crea la base (puerto `5434`, solo en `127.0.0.1`);
2. respalda la base vacía y aplica las migraciones (es el mismo camino que en cada actualización);
3. compila la API e instala las dependencias de la web (`npm ci`).

Luego, en la web: crea un **perfil de búsqueda** (palabras clave, país, regiones aceptadas…),
lanza una búsqueda y revisa los resultados. Desde ahí guardas las ofertas y haces seguimiento de
tus postulaciones.

Si algo falla, `start.ps1` dice qué falta (sale con código `2` si Docker está apagado o falta una
herramienta en el `PATH`). Para actualizar: `git pull` y vuelve a correr `start.ps1`, que respalda
la base antes de aplicar migraciones nuevas.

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

## Fuentes de empleo

Las ofertas vienen de las APIs públicas de [Remotive](https://remotive.com),
[Himalayas](https://himalayas.app), [Jobicy](https://jobicy.com) y
[Get on Board](https://www.getonbrd.com). Selrole respeta sus términos: muestra la fuente junto a cada
oferta, aplica por el enlace que ellas entregan y no supera sus límites de llamadas. Detalle en
[`docs/sources.md`](docs/sources.md).

## Licencia

[MIT](LICENSE).
