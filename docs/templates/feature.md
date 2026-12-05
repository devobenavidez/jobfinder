<!-- Plantilla. Ruta: docs/features/JF-NNN-<slug>.md. Un documento por feature.
     Cada skill escribe SU sección aquí; todo paso posterior CITA este archivo, nunca lo parafrasea. -->

# JF-NNN — Título

- **Nivel:** Feature | Contrato — <una línea: por qué, desde entendimiento / riesgo / resumibilidad>
- **Estado:** En diseño | Listo | En construcción | Cerrado
- **Fecha:** YYYY-MM-DD
- **Módulos:** Profiles | Jobs | Applications | AgentBridge | Sources | Web
- **ADRs:** ADR-NNN (si aplica)

---

## 1. Qué se pidió
<!-- /odd-start. LITERAL: las palabras del usuario, sin reinterpretar. -->

### Problema
Una frase.

### Comportamiento esperado
Lo que el usuario podrá hacer, en lenguaje de uso.

### Reglas
<!-- Cada regla con su ID permanente; el texto completo vive aquí y se copia a docs/rules/<módulo>.md
     en /odd-close. -->
- **APP-001** — ...

### Criterios de aceptación
- [ ] ...

### Fuera de alcance
- ...

### Dudas abiertas
<!-- Vacío para pasar a Estado: Listo. -->

---

## 2. Diseño
<!-- /odd-start. Corto. Solo lo que no es obvio desde docs/architecture.md. -->

### Enfoque
Un párrafo.

### Superficie
| Método | Ruta | Propósito |
|---|---|---|

### Datos
Entidades/campos nuevos o modificados. ¿Migración? ¿destructiva? (destructiva ⇒ nivel Contrato)

### Plan de tests
| Regla / criterio | Test |
|---|---|
| APP-001 | `APP_001_...` |

### Riesgos
- ...

---

## 3. Bitácora de construcción
<!-- /odd-build agrega una entrada por sesión: qué se hizo, qué quedó, dónde retomar. -->

---

## 4. Enmiendas
<!-- Cambios a las secciones 1–2 descubiertos después de "Listo". Se agregan, nunca se reescriben.
     Formato: ### YYYY-MM-DD — qué cambió y por qué (secciones afectadas) -->

---

## 5. Cierre
<!-- /odd-close. -->
- **Implementado:**
- **Verificado:** (reglas con test que pasa, comando de verify y resultado)
- **Pendiente:** (cada ítem con TD-NNN o JF-NNN)
