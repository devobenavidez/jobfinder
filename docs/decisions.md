# Decisiones (ADR)

Formato de cada entrada:

```markdown
## ADR-NNN — [YYYY-MM] Título

**Contexto:** situación que generó la decisión
**Decisión:** qué se decidió
**Alternativas consideradas:**
- Alternativa — por qué se descartó
**Consecuencias:** trade-offs, deuda que deja
**Supersedes:** ADR-NNN        ← omitir si no reemplaza nada
**Feature:** JF-NNN            ← omitir si es fundacional
**Status:** accepted           ← o `superseded by ADR-NNN`
```

Un ADR nunca se borra. El reemplazado se marca `Status: superseded by ADR-NNN` y el nuevo declara
`Supersedes:`. Se escriben con `/odd-adr`.

---

## ADR-001 — [2026-12] ODD ligero en lugar de SDD completo

**Contexto:** el flujo SDD de SVP (`SVP-SPECS`) funciona para un equipo multi-repo con PO, Jira y
contratos compartidos: 28 skills y ~5.700 líneas de `SKILL.md`. Su propio ADR de *ceremonia
proporcional* (SVP-202) ya reconoce que la cadena completa se pagaba incluso en cambios pequeños.
JobFinder es un proyecto personal, un repo, un desarrollador más un agente, sin Jira.

**Decisión:** adoptar los **principios** de ODD con un conjunto mínimo de skills
(`odd-start`, `odd-build`, `odd-verify`, `odd-close`, `odd-adr`, `add-source`) y cuatro niveles de
ceremonia (Explorar, Inline, Feature, Contrato) definidos en `CLAUDE.md`.

Lo que **se toma** de SVP, porque es lo que hace confiable el flujo:
- Nivel de ceremonia por entendimiento / riesgo / resumibilidad, y "ante la duda, sube".
- Un documento por feature, citado y nunca parafraseado, con enmiendas que se agregan al final.
- IDs permanentes con supersesión explícita (reglas, ADRs, deuda) y tests nombrados con el ID.
- Un único gate de verificación con exit codes `0 / 1 / 2` donde `2` nunca es un pase.
- Cierre que separa **implementado / verificado / pendiente**.
- Los skills nunca encadenan el siguiente solos; commit/push solo con confirmación.
- Deuda registrada con ID y podada en cada cierre.

Lo que **se descarta**: Jira y sus guards, submódulo de specs y sincronización entre repos,
tickets por disciplina, sesión de discovery con roles (PO/Tech Lead), Spectral/oasdiff, ramas
`feature/`+`subtask/`, índice generado de reglas (se reconsidera si un archivo de reglas pasa de
~300 líneas), propuestas de migración con aprobación separada (Inline/Feature usan migraciones EF
normales; una migración destructiva es nivel Contrato).

**Alternativas consideradas:**
- Copiar los skills de SVP y recortarlos — descartada: arrastran Jira, submódulos y multi-repo en
  cada paso; recortar deja huecos difíciles de ver.
- Sin skills, solo CLAUDE.md — descartada: el agente pierde los pasos de verificación y cierre,
  que es justo donde más valor aporta la disciplina.
- Instalar la herramienta `gentle-ai` — descartada por la misma razón que en SVP: trae sus propios
  skills y memoria.

**Consecuencias:** menos ceremonia, pero las invariantes son las mismas que en SVP. Si el proyecto
crece (más personas, más repos), el camino natural es subir hacia el modelo de SVP, no inventar uno
tercero.
**Status:** accepted

---

## ADR-002 — [2026-12] Puertos y adaptadores solo en los bordes

**Contexto:** las fuentes de empleo son muchas, heterogéneas y cambian por su cuenta. El resto del
sistema (perfiles, ofertas, postulaciones) es CRUD con lógica moderada.

**Decisión:** monolito modular. Puertos y adaptadores únicamente donde hay variabilidad real:
- `IJobSource` (fuentes de empleo) en `JobFinder.Sources.Abstractions`.
- `IAgentBridge` (exportar prompt / importar resultado del agente).

Los módulos `Profiles`, `Jobs` y `Applications` se organizan por vertical slices y usan EF Core
directamente, sin repositorios ni mappers por capa.

**Alternativas consideradas:**
- Hexagonal completo en todos los módulos — descartada: ceremonia sin variabilidad que la pague.
- Capas clásicas sin puertos — descartada: cada fuente nueva tocaría el núcleo.

**Consecuencias:** agregar una fuente = un adaptador + fixture + suite de contrato, sin tocar
módulos. Si algún módulo crece en reglas, se puede extraer un dominio puro sin cambiar los bordes.
**Status:** accepted

---

## ADR-003 — [2026-12] PostgreSQL en Docker Compose, uso solo local

**Contexto:** se necesita persistencia de perfiles, ofertas, historial y postulaciones, con
búsqueda de texto y configuración flexible por fuente.

**Decisión:** PostgreSQL en `docker-compose.yml`. `jsonb` para la configuración por fuente y por
perfil; `tsvector` para buscar en descripciones. Migraciones con EF Core.

**Alternativas consideradas:**
- SQLite — descartada: sin `jsonb` ni búsqueda de texto equivalentes; el stack del usuario ya es
  Postgres.

**Consecuencias:** requiere Docker Desktop corriendo. Los tests de integración usan Testcontainers.
**Status:** accepted

---

## ADR-004 — [2026-12] Sin API de LLM: puente de prompts por archivos

**Contexto:** el usuario no quiere costos de API. Sí quiere análisis de encaje, brechas y cartas
adaptadas, y ya usa Claude Code.

**Decisión:** la app genera un **prompt determinista** por oferta (misma entrada → mismo prompt,
con hash y versión de plantilla) que incluye perfil, versión del CV, oferta y un **esquema JSON de
salida obligatorio**. Se escribe en `agent/inbox/`. Un skill del proyecto procesa el inbox y
escribe en `agent/outbox/`. La app valida cada resultado contra el esquema y rechaza lo inválido.
También hay "copiar prompt / pegar resultado" en la UI.

**Alternativas consideradas:**
- Llamar a la API de Claude — descartada por costo (reconsiderable: el puerto `IAgentBridge`
  permite agregar un adaptador HTTP sin tocar el resto).
- Puntaje solo por palabras clave — se mantiene como puntaje base determinista, pero no cubre
  brechas ni cartas.

**Consecuencias:** el resultado del agente no es reproducible; se guarda junto al hash del prompt
y la versión de la plantilla para poder comparar.
**Status:** accepted

---

## ADR-005 — [2026-12] OpenAPI code-first con cliente Angular generado

**Contexto:** un solo repo, un solo desarrollador. El contract-first de SVP existe para coordinar
equipos y repos distintos.

**Decisión:** la API expone su OpenAPI desde el código (`Microsoft.AspNetCore.OpenApi`); el cliente
de Angular se genera desde ese documento. `verify.ps1` falla si el cliente generado no coincide con
la API actual.

**Alternativas consideradas:**
- Contract-first con YAML escrito a mano — descartada: doble mantenimiento sin otro consumidor.

**Consecuencias:** el contrato HTTP lo define el código; los cambios incompatibles se detectan al
regenerar el cliente y al compilar Angular.
**Status:** accepted

---

## ADR-006 — [2026-12] Angular Material + Tailwind en lugar de PrimeNG 22

**Contexto:** el diseño de JF-001 eligió PrimeNG + Tailwind. Al construirlo, PrimeNG 22 resultó
publicado bajo la **PrimeUI License** de PrimeTek (`LICENSE.md` de `primeng@22.1.6`), ya no MIT:
- exige una *license key*; sin ella la app muestra "Invalid PrimeUI License" en todas las páginas
  (comprobado en JobFinder);
- la *Community License* es gratuita para personas y empresas pequeñas (< USD 1M de ingresos,
  < 5 desarrolladores, < 10 empleados, < USD 3M de inversión), pero requiere registro y renovación
  anual; el resto necesita la licencia comercial por desarrollador;
- quitar o esquivar la verificación de licencia no está permitido.

Las versiones community hasta la 21.x siguen siendo MIT (`LICENSE.md` de `primeng@21.1.3`; solo las
`-lts` son de pago), pero no soportan Angular 22.

**Decisión:** **Angular Material 22 (Material 3, MIT) para componentes + Tailwind 4 para layout y
utilidades.** El tema vive en `src/material-theme.scss` (`mat.theme`); Tailwind en `src/styles.css`.
Los componentes de Material se ajustan con sus mixins `mat.<componente>-overrides`, no con clases de
Tailwind. Detalle en `docs/architecture.md` §6.

**Alternativas consideradas:**
- PrimeNG 22 con Community License — descartada: dependencia de una key con renovación anual en un
  repo público y de unos términos que ya cambiaron una vez.
- Fijar PrimeNG 21 (MIT) — descartada: obliga a quedarse en Angular 21 y sin actualizaciones de la
  librería.
- Solo Angular CDK + Tailwind (componentes propios) — descartada: hay que construir y mantener
  accesibilidad de diálogos, stepper, tablas y formularios que Material ya trae.

**Consecuencias:**
- Estética Material; personalizarla más allá del tema cuesta más que con un preset de PrimeNG.
- Sin una tabla "todo incluido" como `p-table`: filtros y paginación se arman con `mat-table` +
  `mat-paginator` + `mat-sort` cuando lleguen las pantallas de ofertas (JF-005).
- Bundle inicial de 276 kB frente a 514 kB con PrimeNG (presupuesto por defecto de 500 kB).
- Material y CDK salen con la misma versión que Angular: una actualización menos que coordinar.
**Feature:** JF-001
**Status:** accepted

---

## ADR-007 — [2026-12] Contrato de fuentes de empleo

**Contexto:** JF-002 crea el puerto de fuentes que anticipa ADR-002. De él dependen las primeras
fuentes (JF-003), las ATS (JF-008) y la búsqueda (JF-005), que decide la elegibilidad con lo que
entrega cada fuente. Las fuentes difieren en forma, calidad y términos de uso (Remotive permite ~4
llamadas al día; Remote OK exige atribución). Cambiar el contrato después obliga a tocar cada
adaptador y su fixture.

**Decisión:**
1. **Contrato puro en `JobFinder.Sources.Abstractions`**, sin paquetes ni referencias. Contiene:
   - el puerto y sus datos: `IJobSource`, `SourceDescriptor`, `SourceQuery`, `JobPosting`;
   - los enums y tipos de valor;
   - el vocabulario cerrado de regiones (`Regions`) y la lista ISO 3166-1 alfa-2 (`CountryCodes`);
   - las excepciones tipadas `SourceResponseException` y `SourceRateLimitedException`.

   `Modules` depende solo de esto.
2. **El trabajo común vive en las clases base de `JobFinder.Sources`**
   (`JsonApiSource<TResponse>`, `AtsSource<TSettings, TResponse>`; corregido el 2026-12-06 por la
   enmienda de JF-002):
   - hacen el HTTP, deserializan y convierten el HTML a texto;
   - **validan cada oferta antes de entregarla**: la inválida se descarta y se registra en el log
     (SRC-008), y un `ExternalId` repetido conserva la primera.

   El adaptador solo implementa `BuildRequest` y `Map`.
3. **Lo desconocido queda vacío** (SRC-001): el adaptador nunca supone países, regiones, salario,
   seniority ni modalidad.
4. **Términos de uso en el código de la fuente:**
   - `SourceDescriptor` declara `RateLimitPolicy(Permits, Window)` y `Attribution`; *ampliado el
     2026-12-07 por ADR-009:* también `CachePolicy(FreshFor, MaxAge)`;
   - un test exige que el `Id` de cada fuente real esté en `docs/sources.md`.
5. **Un cliente HTTP compartido** (`job-sources`):
   - resiliencia estándar (reintentos con `Retry-After`, timeouts), con un circuito por dominio.
     *Ajustado el 2026-12-06 por las enmiendas de JF-002 (Correcciones de la verificación, Segunda y
     Tercera verificación):* un `429` no se reintenta ni cuenta para el circuito; es
     `SourceRateLimitedException` y bloquea la fuente hasta su `Retry-After`;
   - `RateLimitHandler` **dentro** de la resiliencia, para que cada intento consuma cupo;
   - sin cupo, lanza `SourceRateLimitedException`, que no se reintenta ni espera (SRC-010);
   - el limitador es de ventana fija por fuente, con `TimeProvider` y **en memoria** hasta JF-005,
     que lo persiste; *ampliado el 2026-12-07 por ADR-009:* el estado se guarda por el puerto
     `ISourceRateLimitStore` y, si no se puede guardar, la llamada no sale;
   - `User-Agent` genérico configurado en `SourcesOptions` y validado al arrancar (SRC-011).
     *Ajustado el 2026-12-06 (JF-002, Tercera verificación):* por defecto `JobFinder/0.1`, solo
     tokens `Nombre/versión` (sin correo, URL ni dominio) e impuesto en cada intento.
6. **Registro por escaneo de ensamblado** (SRC-012): no hay lista de fuentes a mano.
7. **HTML → texto con AngleSharp** (MIT, parser HTML5) y un recorrido propio que respeta los bloques
   y decodifica entidades. *Precisado el 2026-12-06 (JF-002, Tercera verificación):* una etiqueta
   escapada es contenido, no marcado; solo una descripción escapada entera se convierte.
8. **Suite de contrato** `JobSourceContractTests<TSource>`:
   - cubre las 7 comprobaciones de `docs/architecture.md` §2;
   - se prueba con dos fuentes de mentira (JSON y ATS) que viven solo en
     `JobFinder.Sources.ContractTests`.

**Alternativas consideradas:**
- Clases base y validación dentro de `Sources.Abstractions` — descartada: arrastraría AngleSharp y
  HTTP hacia `Modules`, que solo debe conocer el contrato.
- Rechazar la respuesta entera si una oferta es inválida — descartada: un dato malo de la fuente
  dejaría la búsqueda sin resultados; se prefiere descartar y registrar.
- Esperar a que se libere cupo al llegar al límite — descartada: con límites diarios (Remotive) la
  espera es de horas; cortar y avisar es explícito.
- Limitador fuera de la resiliencia — descartada: los reintentos saldrían sin contar y podrían
  superar el límite real.
- Un cliente HTTP con nombre por fuente — pospuesta: hoy ninguna fuente necesita timeouts propios;
  se puede pasar a eso sin tocar el contrato.
- Limpiar HTML con regex o HtmlAgilityPack — descartadas: la regex rompe con HTML real; con
  HtmlAgilityPack, que no sigue el algoritmo HTML5, había que escribir el mismo recorrido.
- Persistir el contador ya — descartada para JF-002: agrega tabla y migración y nada llama a fuentes
  reales hasta JF-005.

**Consecuencias:**
- Agregar una fuente es un adaptador, un fixture y una clase de test (`/add-source`); un cambio
  de contrato es nivel Contrato y toca todos los adaptadores.
- El limitador en memoria se reinicia con la API: riesgo aceptado hasta JF-005, que no cierra sin
  persistirlo.
- `SettingsType` como `Type?` acopla el contrato a reflexión. Se revisa en JF-004, cuando el wizard
  lo use.
- Dependencia nueva: AngleSharp 1.11.0 (reciente, 2026-11-24; si falla, se fija la 1.10.x).
**Feature:** JF-002
**Status:** accepted

---

## ADR-008 — [2026-12] Esquema del perfil generado desde el código y versiones como snapshots

**Contexto:** JF-004 crea los perfiles de búsqueda, versionados: cada búsqueda y postulación debe
poder decir con qué definición exacta se hizo. La definición del perfil tendrá un JSON Schema que
JF-014 entregará a un agente externo para generar perfiles desde un CV (mismo patrón que ADR-004:
esquema obligatorio y salida validada). Hay que decidir de dónde sale ese esquema, cuándo cambia de
versión y cómo se guardan las versiones del perfil.

**Decisión:**
1. **La fuente de verdad es el record C# `ProfileDefinition`.** El JSON Schema se **genera** desde él
   con `JsonSchemaExporter` (System.Text.Json) y se enriquece al generarlo con lo que el tipo no
   expresa:
   - obligatorios;
   - listas cerradas tomadas del código: `Regions`, `CountryCodes`, modalidad y seniority;
   - patrones de moneda (ISO 4217) e idioma (ISO 639-1);
   - descripciones para el agente.

   El resultado se versiona en `agent/schemas/profile.v<N>.schema.json`; un test falla si el archivo
   no coincide con lo que genera el código (como `api:check` con el cliente Angular). El backend
   valida con FluentValidation, y un test comprueba que lo que acepta también valida contra el
   esquema.
2. **`schemaVersion` cambia solo con cambios incompatibles.** Agregar un campo opcional mantiene la
   versión (se regenera el archivo). Quitar o renombrar un campo, volverlo obligatorio, restringir
   valores o cambiar su significado crea la versión siguiente:
   - se agrega `profile.v<N+1>.schema.json` y se **conservan** los anteriores;
   - lo guardado nunca se reescribe: cada versión del perfil conserva su `schemaVersion` y una
     función `v<N> → v<N+1>` la convierte en memoria al leerla;
   - un JSON de una versión anterior (JF-014) se valida contra su esquema y se convierte, o se
     rechaza con un mensaje claro si ya no se puede convertir;
   - ese cambio es nivel **Contrato**.
3. **Cada versión del perfil es un snapshot inmutable.** `search_profile_versions` guarda la
   definición completa como `jsonb`, con `schema_version` y fecha, y nunca se actualiza;
   `search_profiles` solo lleva id, nombre actual (para el índice único de activos), versión vigente
   y `archived_at`. "Qué cambió" se calcula al leer, comparando versiones consecutivas campo por
   campo. Búsquedas y postulaciones (JF-005, JF-006) apuntan a `(perfil, número de versión)`.

**Alternativas consideradas:**
- JSON Schema escrito a mano y validación con una librería de JSON Schema — descartada: doble
  mantenimiento (esquema, record y listas cerradas copiadas) y una dependencia más.
- Esquema y record escritos a mano en paralelo — descartada: es la opción que más se desincroniza.
- Subir `schemaVersion` con cada cambio, aunque sea un campo opcional — descartada: obliga a
  convertir y mantener versiones por cambios que no rompen nada.
- Guardar solo las diferencias entre versiones — descartada: reconstruir una versión recorre la
  cadena, y un eslabón roto corrompe todas las siguientes.
- Columnas relacionales por campo (y tablas hijas para listas) — descartada: cada campo nuevo es una
  migración y versionarlo multiplica tablas; el volumen (pocos perfiles, pocas versiones) no lo pide.

**Consecuencias:**
- El esquema que ve el agente nunca se desalinea del código ni de los vocabularios; a cambio, lo que
  el esquema no puede expresar (que una fuente exista, el nombre único) solo lo valida el backend.
- Consultar perfiles por un campo de la definición es sobre `jsonb`; aceptable para el volumen.
- Las funciones de conversión entre versiones se acumulan; se podan solo si ningún perfil guardado
  ni JSON aceptado usa ya la versión vieja.
- `SettingsType` (ADR-007, TD-004) no se revisa en JF-004, como anticipaba ADR-007: ninguna fuente
  integrada tiene settings, así que pasa a JF-008.
**Feature:** JF-004
**Status:** accepted

---

## ADR-009 — [2026-12] Política de caché en el descriptor y limitador persistente

**Contexto:** JF-005 ejecuta búsquedas reales contra las fuentes. ADR-007 dejó el limitador en
memoria "hasta JF-005, que lo persiste": un reinicio de la API olvida lo consumido y, con Remotive
(4/día), eso basta para pasarse del límite. Además, JF-005 reusa la última respuesta buena de cada
fuente (si es reciente, en lugar de llamar; si la fuente está limitada o caída, como respaldo), y
cuánto puede reusarse depende de cada fuente: de su límite y, en Get on Board, de sus términos
(T&C §7.1: refrescar cada 24 h y quitar en 24 h lo que la API ya no devuelve). El limitador vive
dentro de la canalización HTTP de `JobFinder.Sources` y cuenta cada intento, reintentos incluidos,
así que el módulo `Jobs` no puede llevar la cuenta desde afuera.

**Decisión:**
1. **Puerto `ISourceRateLimitStore` en `Sources.Abstractions`** (contrato puro, sin paquetes): carga
   el estado de todas las fuentes y guarda el de una (inicio de ventana, permisos usados, bloqueo por
   `429`). `Persistence` lo implementa sobre la tabla `source_rate_limits` (y pasa a referenciar
   `Sources.Abstractions`); las pruebas de fuentes usan una implementación en memoria.
   - `SourceRateLimiter` sigue siendo la autoridad en memoria (con su `lock`), carga el estado al
     arrancar y **escribe cada cambio** en el puerto antes de dejar salir la llamada.
   - **Si no se puede guardar, la llamada no sale** y la fuente cuenta como fallida
     (`SourceResponseException`); si no se pudo cargar al arrancar, ninguna fuente se llama hasta
     cargarlo. Una base caída nunca hace superar un límite.
   - Un solo proceso local: sin bloqueo de filas en Postgres.
2. **`SourceDescriptor` gana `CachePolicy Cache`, obligatorio:**
   `CachePolicy(TimeSpan FreshFor, TimeSpan? MaxAge)`.
   - `FreshFor`: cuánto se reusa una respuesta sin llamar (Remotive 6 h; Jobicy, Himalayas y Get on
     Board 1 h).
   - `MaxAge`: el límite que fijan los términos (`null` si no fijan; Get on Board 24 h). Una respuesta
     guardada más vieja no se usa ni de respaldo, y las ofertas guardadas sin confirmar en ese plazo
     se retiran.
   - La suite de contrato exige `FreshFor > 0` y `FreshFor ≤ MaxAge`; `docs/sources.md` declara los
     valores y un test exige que coincidan (SRC-014).
3. **El caché de respuestas y el retiro viven en `Jobs`, fuera del contrato.** Se guardan las ofertas
   ya validadas por la clase base (no el HTTP crudo), con clave id de la fuente + hash del
   `SourceQuery` serializado en forma canónica. El retiro es genérico para toda fuente con `MaxAge`
   (sin código especial para Get on Board) y corre al arrancar, cada hora y al inicio de cada
   búsqueda.

**Alternativas consideradas:**
- Puerto del almacenamiento en `JobFinder.Sources` e implementación en la API — descartada: pone
  acceso a datos en el host; EF vive en `Persistence`.
- Bloquear la fila en Postgres en cada intento (`SELECT … FOR UPDATE`) — descartada: más lento y
  complejo, solo sirve con varios procesos.
- Contar las llamadas desde `Jobs` — descartada: no ve los reintentos, que también consumen cupo.
- `CachePolicy` opcional con valor por defecto — descartada: una fuente nueva heredaría un caché que
  nadie decidió.
- Antigüedades en `appsettings` — descartada: los términos quedarían fuera del código de la fuente
  (ADR-007 punto 4).
- Cachear la respuesta HTTP en la clase base — descartada: guarda cuerpos crudos y obliga a volver a
  mapear, y no sabe de ejecuciones ni de respaldo.

**Consecuencias:**
- Cambia el contrato: los 4 adaptadores, las 2 fuentes de mentira, la suite y `docs/sources.md`
  (columna de caché). Las ATS de JF-008 nacen declarando su caché.
- Una escritura en la base por intento de llamada: pocas por búsqueda, aceptable.
- Con la base caída no se consulta ninguna fuente: se prefiere a arriesgar un límite.
- El retiro depende de que la API corra; por eso corre también al arrancar y al buscar, y la app nunca
  usa datos de Get on Board con 24 h o más. Lo guardado solo vive en la máquina del usuario.
- Se cierra el riesgo aceptado en ADR-007 (limitador que se reinicia con la API). TD-004 sigue igual.
**Feature:** JF-005
**Status:** accepted

## ADR-010 — [2026-12] Snapshot de la postulación según la política de caché de la fuente

**Contexto:** una postulación (JF-006) es un dato del usuario que nunca se borra solo, y la
arquitectura (§5) decía que guarda un snapshot de la oferta al aplicar. Pero Get on Board prohíbe
guardar su contenido más de 24 h (§7.1 de sus términos; ADR-009 lo modela como `MaxAge`), y JF-005
retira esas ofertas de `job_postings`. Guardar una copia completa en la postulación sería guardar la
oferta por otra puerta; no guardar nada dejaría al usuario sin registro de dónde aplicó. Además, la
postulación no puede depender de una fila que el retiro borra.

**Decisión:**
1. **El snapshot depende del `CachePolicy` de la fuente.**
   - Sin `MaxAge`: snapshot completo (título, empresa, descripción, salario, ubicación, enlaces).
   - Con `MaxAge`: solo título y empresa **confirmados o editados por el usuario** (prellenados al
     marcar), enlace para aplicar y fecha. La descripción, el salario y la ubicación se leen vivos de
     `job_postings` mientras la oferta esté vigente (JOB-011); después se muestra el aviso
     "Oferta de <fuente>: contenido retirado según sus términos".
   - Es genérico: ningún código especial para Get on Board en `Applications`.
2. **La postulación apunta al grupo (`group_id`), sin FK a `job_postings`.** El retiro de JF-005 no
   sabe de postulaciones y no las toca.
3. **Nada archiva ni elimina una postulación salvo el usuario**, aunque su oferta se retire.
4. **Identidad del grupo:** `posting_identities.key` es sha256 de `fuente|id externo` y sobrevive al
   retiro. Seudoniza, no anonimiza (el id de Get on Board se puede adivinar desde la oferta pública);
   se acepta porque la herramienta es local y la clave no guarda texto de la oferta. Esta nota
   resuelve TD-010.

**Alternativas consideradas:**
- Snapshot completo también para Get on Board — descartada: lectura discutible de §7.1; la
  postulación sería una copia de la oferta sin límite de tiempo.
- Guardar solo el enlace — descartada: se pierde el registro de qué cargo y qué empresa.
- Guardar título y empresa automáticamente, sin confirmación — descartada: sigue siendo una copia de
  la API; confirmados por el usuario pasan a ser su dato.
- FK a `job_postings` con un retiro que se salte las postuladas — descartada: §7.1 no lo permite y
  acopla el retiro de `Jobs` con `Applications`.
- Reglas por fuente dentro de `Applications` — descartada: rompe ADR-002 y ADR-009 (los términos
  viven en el descriptor de la fuente).

**Consecuencias:**
- Las postulaciones de Get on Board tienen menos detalle pasadas 24 h; quien quiera conservarlo puede
  pegarlo en una nota propia (una nota del usuario es su dato).
- Una postulación puede tener distinto detalle según la fuente; la pantalla lo muestra con el aviso
  de contenido retirado, no como un error.
- Aplica a cualquier fuente futura con `MaxAge` (p. ej. las ATS de JF-008) sin tocar `Applications`.
- Se amplía `docs/architecture.md` §5. Se cierra TD-010.
**Feature:** JF-006
**Status:** accepted

---

## ADR-011 — [2026-12] Ofertas cerradas: vencimiento, consulta de estado y listado completo

**Contexto:** JF-010 deja de mostrar las ofertas cerradas. Pedir la página de una oferta para saber
si sigue viva sería scraping (Himalayas y Remotive restringen el acceso automatizado), así que solo
vale lo que dan las APIs, y cada fuente da algo distinto:
- Himalayas y Jobicy traen `expiryDate` en cada oferta.
- Jobicy ofrece `/api/jobs/status`, gratis, en lotes de hasta 100 ids, con "pasadas de una vez por
  hora o menos". Su spec dice que `unknown` no confirma el cierre y que desaparecer del feed no
  prueba nada.
- Remotive responde la categoría entera con `job-count` y `total-job-count`: si coinciden, lo que
  falta ya no está publicado.
- Get on Board ya se retira a las 24 h (ADR-009).

El contrato (ADR-007) no tiene vencimiento ni consulta de estado, y `Jobs` no puede tener código
especial por fuente (ADR-002).

**Decisión:**
1. **`JobPosting` gana `DateTimeOffset? ExpiresAt = null`**, como último parámetro opcional del
   record. Solo lo llena una fuente cuya API lo da (SRC-015). La clase base lo valida: si es
   anterior a `PublishedAt`, lo deja vacío y lo registra (SRC-001). Vencida = `ExpiresAt` ≤ ahora.
2. **Consulta de estado como capacidad opcional:** `IJobStatusSource : IJobSource` en
   `Sources.Abstractions`, con
   `GetStatusesAsync(IReadOnlyCollection<string> externalIds, CancellationToken)` →
   `PostingStatus { Open, Closed, Unknown }` por id. Sus términos van en el descriptor:
   `StatusCheckPolicy? StatusCheck` = `(int BatchSize, RateLimitPolicy RateLimit, bool AvoidMinuteZero)`.
   - El límite es propio (clave `<id>/status` en el mismo limitador persistente de ADR-009), así la
     pasada de estado no consume el cupo de la búsqueda.
   - El HTTP lo hace la clase base (SRC-010); el adaptador arma la petición y mapea. Solo Jobicy la
     implementa.
   - `Unknown` nunca cierra.
3. **Listado completo declarado:** `SourceDescriptor.ListingIsComplete` (por defecto `false`)
   promete que cada respuesta válida trae el listado entero de su consulta. El adaptador lo
   garantiza (Remotive: si `job-count` ≠ `total-job-count`, `SourceResponseException`, y la búsqueda
   usa la respuesta guardada, JOB-010). En `Jobs`, una oferta de una fuente con `ListingIsComplete`
   que no viene en una respuesta nueva y válida para la misma consulta queda cerrada por ausencia.
4. **El cierre es genérico y reversible en `Jobs`:** `job_postings` guarda `expires_at`,
   `closed_at` y `closed_by` (vencimiento / fuente / ausencia). Si la fuente vuelve a entregarla
   abierta (o con un vencimiento futuro), se reabre. Cerrar nunca borra la oferta ni toca el retiro
   de ADR-009, y nunca toca postulaciones (APP-009 solo avisa).
5. **Pasada de estado:** corre dentro del servicio horario de retiro, sobre las ofertas no cerradas
   de las fuentes con `IJobStatusSource` vistas en los últimos 30 días o con postulación, en lotes
   de `BatchSize`, y nunca en el minuto 00 si `AvoidMinuteZero`.

**Alternativas consideradas:**
- `ExpiresAt` como propiedad `init` o dentro de `Extra` — descartadas: la propiedad queda fuera de
  la forma posicional que usa todo el contrato; en `Extra` no tiene tipo ni validación.
- `GetStatusesAsync` en `IJobSource` con "desconocido" por defecto — descartada: obliga a todas las
  fuentes a declarar algo que no tienen y esconde cuáles consultan de verdad.
- Cliente de Jobicy directo en `Jobs` — descartada: rompe ADR-002 y saltea limitador y
  `User-Agent`.
- Compartir el límite de la búsqueda — descartada: con Jobicy a 1/hora, la pasada de estado dejaría
  sin búsqueda esa hora.
- Pedir la página o hacer `HEAD` al enlace de aplicar — descartada: scraping contra los términos.
- Cerrar por ausencia en cualquier fuente — descartada: en búsquedas por palabra clave (Himalayas,
  Jobicy) faltar no prueba nada (Jobicy lo dice).
- Cerrar Remotive solo tras dos ausencias seguidas — descartada: con la respuesta completa
  verificada no aporta y demora hasta 12 h.

**Consecuencias:**
- Cambia el contrato:
  - `Sources.Abstractions`: `ExpiresAt`, `IJobStatusSource`, `PostingStatus`, `StatusCheckPolicy` y
    `ListingIsComplete`;
  - las clases base;
  - los adaptadores de Himalayas, Jobicy y Remotive;
  - la suite de contrato, que suma la validación de `ExpiresAt`, una suite para `IJobStatusSource`
    y "listado completo exige respuesta completa";
  - las columnas de `docs/sources.md`.

  Get on Board y las fuentes de mentira solo se recompilan.
- Se graba **un** fixture real de `/api/jobs/status` (una llamada).
- La inferencia de Remotive depende de un campo que no documentan como contrato: si cambia, el
  adaptador falla en lugar de cerrar ofertas por error.
- Una oferta puede cerrarse y reabrirse; las ejecuciones anteriores la marcan según su estado actual
  (JOB-014).
- Se amplía `docs/architecture.md` §2.
**Feature:** JF-010
**Status:** accepted

---

## ADR-012 — [2026-12] Versionado de plantillas y esquemas de salida del agente

**Contexto:** JF-007 estrena el puente al agente (ADR-004) con la plantilla `match.v1` y el record
`AgentAnalysisResult` del que se genera `match.v1.schema.json`. ADR-008 ya decidió cómo versionar
el esquema del **perfil** (generado desde código, archivos conservados, bump explícito, snapshots
inmutables). Falta la decisión análoga para los **artefactos del agente**: cómo evoluciona la
plantilla `<template>.v<N>.md` (texto) y su esquema de salida `<template>.v<N>.schema.json`,
cuándo sube de versión y qué pasa con los análisis ya guardados. Sin esta decisión cualquier
edición futura al prompt o al esquema corre el riesgo de dejar análisis guardados que ya no se
pueden interpretar, o prompts del inbox que un agente actualizado no procesa igual.

**Decisión:**
1. **Fuente de verdad del esquema:** el record C# (`AgentAnalysisResult`, y análogos futuros). El
   JSON Schema `agent/schemas/<template>.v<N>.schema.json` se **genera** desde él con
   `JsonSchemaExporter`, enriquecido con lo que el tipo no expresa (obligatorios, enumeraciones
   cerradas, descripciones). Un test (`AGT_002_schema_matches_generated`) falla si el archivo y lo
   generado no coinciden; `verify.ps1` lo corre, igual que `api:check` con el cliente Angular.
2. **Fuente de verdad de la plantilla:** archivo Markdown en `agent/templates/<template>.v<N>.md`,
   versionado en el repo. Un test (`AGT_001_same_input_produces_same_prompt_and_hash`) comprueba
   que misma entrada + misma plantilla + mismo record genera siempre el mismo texto y mismo
   `sha256`.
3. **`templateVersion` sube solo con cambios incompatibles**, en el esquema o en la plantilla.
   Agregar un campo opcional al record (y regenerar el archivo), reordenar instrucciones sin
   cambiar el significado, o afinar la redacción sin cambiar el contrato con el agente, no sube
   la versión. Lo que sí sube:
   - **En el esquema:** quitar o renombrar un campo, volverlo obligatorio, restringir valores,
     cambiar el tipo o cambiar el significado.
   - **En la plantilla:** cambiar qué se le pide al agente que haga, qué campos del perfil o de
     la oferta recibe, el formato en el que debe responder o el contrato de "cuándo creas el
     `.done`".
   - Un bump crea `<template>.v<N+1>.md` y `<template>.v<N+1>.schema.json`; los anteriores se
     conservan.
4. **Los análisis guardados conservan su `template_version` y nunca se re-interpretan.** Un
   `agent_analyses` guardado con `template_version = "match.v1"` sigue leyéndose con
   `match.v1.schema.json`. Si el usuario quiere la plantilla nueva, re-analiza (AGT-005): se crea
   una fila nueva con la versión nueva; la vieja no desaparece.
5. **No hay conversión automática entre versiones** (a diferencia de ADR-008, que convierte
   perfiles vN → vN+1 al leerlos para el wizard). El resultado del agente es inmutable; convertir
   entre esquemas sería adivinar sobre un texto probabilista. El camino correcto es re-analizar.
6. **Un bump de versión de plantilla o esquema es nivel Contrato.** Igual que un cambio al
   esquema del perfil (ADR-008) o al contrato de `Sources.Abstractions` (ADR-007): pide
   `/odd-adr` nuevo y `/odd-verify` lanza revisión independiente.
7. **Alcance:** aplica a todas las plantillas/esquemas del agente, presentes y futuras
   (`match.v<N>`, `cover.v<N>`, `batch.v<N>`…). Cada una tiene su propia línea de versiones; un
   bump de `match` no afecta a `cover`.

**Alternativas consideradas:**
- JSON Schema escrito a mano, sin generarse del record — descartada: doble mantenimiento (record,
  enumeraciones cerradas y esquema copiados). Mismo error que evitó ADR-008 para el perfil.
- Sin versionado explícito, un solo `match.schema.json` que se edita — descartada: cualquier
  cambio incompatible rompe silenciosamente los análisis guardados y el invariante de CLAUDE.md
  ("lo probabilista queda encerrado entre dos pasos deterministas") pierde la referencia estable.
- Auto-migración entre versiones (como ADR-008 para perfiles) — descartada: un perfil tiene
  estructura cerrada; convertirlo entre versiones es mecánico. Un análisis tiene campos
  narrativos; convertirlo sería adivinar sobre un texto probabilista. Re-analizar es más barato
  y honesto.
- SemVer completo (MAJOR.MINOR.PATCH) por plantilla — descartada: más ceremonia sin retorno con
  un único agente consumidor y cadencia baja.
- Un solo versionado para todas las plantillas (`agent.v1` abarca match + cover + batch) —
  descartada: acopla líneas de evolución independientes.
- Guardar solo diferencias entre versiones — descartada: reconstruir una versión recorre la
  cadena; un eslabón roto corrompe todas las siguientes (mismo argumento que ADR-008).
- Permitir bumps de plantilla a nivel Feature — descartada: un cambio incompatible invalida la
  comparabilidad de análisis entre sesiones; sin ADR y sin revisión independiente la trazabilidad
  se cae.

**Consecuencias:**
- `agent/templates/` y `agent/schemas/` crecen con el tiempo. Cada cambio incompatible agrega dos
  archivos; nunca se borran salvo que se verifique que ningún análisis guardado usa esa versión.
  A cambio, cualquier análisis se puede leer con el esquema correcto sin ambigüedad.
- El esquema no puede expresar todo (que `TemplateVersion` del JSON coincida con el archivo que
  lo validó, que `prompt_sha256` corresponda al prompt generado). El backend valida lo que el
  esquema no alcanza, y un test lo cubre.
- Un cambio incompatible pide ADR nuevo y revisión independiente. Intencional: un bump es una
  decisión con consecuencias y el flujo Contrato lo enmarca.
- Los análisis viejos no tienen conversión automática. El usuario ve el histórico con sus
  etiquetas de versión, y si quiere la plantilla nueva, re-analiza.
- Deuda: la poda de versiones viejas (plantillas y esquemas que ya nadie usa) queda manual por
  ahora; un JF futuro puede comprobarlo cruzando con `agent_analyses.template_version` y los
  inbox vigentes. No urgente.
- Se amplía `docs/architecture.md` §3.

**Feature:** JF-007
**Status:** accepted
