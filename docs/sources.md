# Fuentes de empleo

Catálogo de fuentes. **Antes de integrar o cambiar una fuente se revisa su fila.** La columna
*Términos* se refleja en el `SourceDescriptor` (`RateLimit`, `Attribution`). `/add-source`
mantiene este archivo.

Estado: `integrada` · `candidata` (probada, sin adaptador) · `descartada` (con motivo).
Última verificación en vivo de las candidatas: **2026-12-05** (todas respondieron HTTP 200 salvo
las indicadas). Las integradas llevan su propia fecha.

## Agregadores (búsqueda por palabra clave)

| Id | Endpoint | Key | Campo de apply | Datos útiles | Términos / límites | Estado |
|---|---|---|---|---|---|---|
| `himalayas` | `GET https://himalayas.app/jobs/api/search?q=&country=` (20 por página, `page=`; un país por petición, incluye las abiertas a todo el mundo) | No (key gratis opcional, `Authorization: Bearer`; la doc dice que el acceso anónimo es "durante la migración") | `applicationLink` (página de Himalayas, **sin cambios**) | `locationRestrictions` (nombres de país en inglés; vacío = todo el mundo), `seniority[]`, salario por `salaryPeriod`, `pubDate` (última actualización) | **Atribución visible** a Himalayas con enlace; `applicationLink` sin cambios en el botón de aplicar (no reemplazar por el ATS); no reenviar a otros portales, Google Jobs ni LinkedIn; quitar las vencidas. Sin key no publican cifra (con key: 60/min, 10.000/día): `RateLimit` 30/hora | **integrada** (2026-12-06) |
| `getonbrd` | `GET https://www.getonbrd.com/api/v0/search/jobs?query=&per_page=&lang=en&expand=["company","seniority","modality"]` (spec: `getonbrd.com/doc/openapi.yaml`; `per_page` máx. 120) | No | `links.public_url` (aplicar en su página, T&C §7.1 b) | `remote_modality` (`fully_remote`/`remote_local` → remoto sin alcance de países; `hybrid`/`no_remote` → país de la oficina en `countries`), `seniority.locale_key`, `min_salary`/`max_salary` (**USD por mes**: convención de la web y T&C §1.1; la API no da moneda); foco LATAM | T&C §7.1 (v1.3, 2026-11-20): "Get on Board" como fuente junto a cada oferta con enlace a `public_url`; título, empresa, salario y ubicación sin cambios; **refrescar cada 24 h y quitar en 24 h lo que la API ya no devuelva** (afecta a JF-005 y al snapshot de JF-006: decidir con ADR); sin entrenar modelos ni perfilar profesionales; sin cifra de límite publicada: `RateLimit` 30/hora; sin SLA | **integrada** (2026-12-06) |
| `jobicy` | `GET https://jobicy.com/api/v2/remote-jobs?count=&geo=&industry=&tag=` | No | `url` | `jobGeo`, `jobLevel`, salario; catálogos `?get=locations`, `?get=industries` | `count` máx. 100 | candidata |
| `remotive` | `GET https://remotive.com/api/remote-jobs?search=&category=&limit=` | No | `url` | `candidate_required_location`, `salary` | Ofertas con 24 h de retraso; **máx. ~4 llamadas/día**; atribución a Remotive; no republicar en Google Jobs/LinkedIn | candidata |
| `remoteok` | `GET https://remoteok.com/api?tag=` | No | `url` | tags, salario | **Atribución obligatoria**: enlace *follow* a la oferta en Remote OK y mencionar "Remote OK"; sin logo. Suspenden si no | candidata |
| `workingnomads` | `GET https://www.workingnomads.com/api/exposed_jobs/` | No | `url` | categoría, ubicación | Feed completo, sin búsqueda | candidata |
| `hn-hiring` | `GET https://hn.algolia.com/api/v1/search?tags=comment,story_<id>` | No | dentro del texto | Hilo mensual "Who is hiring" | Requiere extraer datos del texto libre | candidata |
| `arbeitnow` | `GET https://www.arbeitnow.com/api/job-board-api` | No | `url` | flag `remote` | Mayormente presencial en Alemania; términos ambiguos sobre uso | candidata (baja prioridad) |
| `adzuna` | `GET https://api.adzuna.com/v1/api/jobs/{country}/search/{page}` | Sí, gratis con registro | `redirect_url` | Cobertura EE. UU./Canadá | ~25/min, 250/día, 2.500/mes | candidata (sin probar) |
| `jsearch` | OpenWebNinja JSearch | Sí | `job_apply_link` | Agrega Google Jobs (LinkedIn, Indeed…) | **200 llamadas/mes** en plan gratis: solo bajo demanda | candidata (sin probar) |
| `jooble` | `POST https://jooble.org/api/{key}` | Sí, por formulario | `link` | — | ~500 llamadas **en total** por key | candidata (sin probar) |
| `themuse` | `https://www.themuse.com/api/public/jobs` | — | — | — | Respondió 404 el 2026-12-05 | descartada |
| `linkedin` / `indeed` (scraping, ej. python-jobspy) | — | — | — | — | Contra sus términos de uso; bloquean IP | descartada |

## ATS por empresa (todas las ofertas de una empresa)

| Id | Endpoint | Key | Campo de apply | Notas | Estado |
|---|---|---|---|---|---|
| `greenhouse` | `GET https://boards-api.greenhouse.io/v1/boards/{board}/jobs?content=true` | No (lectura) | `absolute_url` | `board` = slug de la URL de empleos | candidata |
| `lever` | `GET https://api.lever.co/v0/postings/{site}?mode=json` | No | `applyUrl` (formulario directo) | Algunas cuentas en `api.eu.lever.co` | candidata |
| `ashby` | `GET https://api.ashbyhq.com/posting-api/job-board/{board}?includeCompensation=true` | No | `applyUrl` (formulario directo) | Respetar `isListed=false` | candidata |

Las listas de empresas a vigilar viven en los settings del perfil (no en este archivo).
