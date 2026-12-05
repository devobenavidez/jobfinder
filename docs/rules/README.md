# Reglas

Un archivo por módulo. Prefijo de ID por módulo, así no colisionan y no hace falta calificarlos:

| Prefijo | Archivo | Módulo |
|---|---|---|
| `SRC` | `sources.md` | Contrato de fuentes y adaptadores |
| `PRF` | `profiles.md` | Perfiles de búsqueda |
| `JOB` | `jobs.md` | Búsqueda, elegibilidad, puntaje, duplicados |
| `APP` | `applications.md` | Postulaciones y seguimiento |
| `AGT` | `agent.md` | Puente al agente |

Formato de una regla:

```markdown
### APP-003 — Una postulación sin cambios por N días se marca "sin respuesta"
N viene del perfil (por defecto 21). La marca no archiva ni elimina.
- **Feature:** JF-006
- **Test:** `APP_003_marks_stale_after_n_days_without_change`
- **Supersedes:** APP-00X        ← solo si reemplaza otra
```

Obsoleta: se agrega `[DEPRECATED] YYYY-MM-DD → APP-00Y` al título. Nunca se borra ni se renumera.
Las reglas nacen en el documento de feature y `/odd-close` las copia aquí.
