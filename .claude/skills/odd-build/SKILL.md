---
name: odd-build
description: Implements a JobFinder feature from its document docs/features/JF-NNN-*.md — backend (.NET) and/or frontend (Angular) — test-first per rule, then runs the local verify. Appends a build-log entry so the work is resumable. Use after /odd-start marked the feature Listo, or to resume a feature in progress.
---

# odd-build

**Usage:** `/odd-build JF-NNN`

You implement **one feature** from its document. User-facing text in **Spanish**; code in English.

---

## Preconditions (stop if any fails, explain in Spanish)

1. `docs/features/JF-NNN-*.md` exists. If not: Inline work needs no skill; otherwise run
   `/odd-start JF-NNN`.
2. `Estado` is `Listo` or `En construcción`. If `En diseño`: list the *Dudas abiertas* and stop —
   unless the user answers them now; then record the answers in section 1 and continue.
3. If *Riesgos* says "ADR requerido": the ADR must exist in `docs/decisions.md` and be listed in
   the document's `ADRs:` line. Otherwise stop and recommend `/odd-adr`.

## Step 1 — Load context (bounded)

- The feature document **whole**, including *Enmiendas* (they override what they amend) and the
  last *Bitácora* entry (resume from there).
- `docs/architecture.md` sections for the modules in `Módulos:` — they are the guardrails.
- Only the rules and ADRs the document cites.
- The existing code of the touched modules (read neighbors before writing; match their style).

Set `Estado: En construcción` if it was `Listo`.

## Step 2 — Short plan in chat

Before editing, show a short plan in Spanish: files to create/change per module, order, and which
test covers which rule (from the document's *Plan de tests*). Proceed unless the user objects.
If the plan needs anything the document does not say — new behavior, a new rule, a different
contract — **stop**: that is an amendment (Step 5), not an implementation detail.

## Step 3 — Implement test-first

For each rule / criterion, in the plan's order:
1. Write the test named with the rule ID (`APP_003_...`). Run it and see it **fail for the right
   reason** (RED).
2. Implement the minimum to make it pass. Run it (GREEN).
3. Add one test that proves existing behavior is unchanged when the change touches existing code.

Conventions (authority: `docs/architecture.md`):
- Backend: vertical slice per use case, `JobFinderDbContext` directly, FluentValidation,
  `ProblemDetails`, `TimeProvider` for time, `Guid.CreateVersion7()`.
- Sources: never reference concrete sources from `Modules`. Contract changes only if the level is
  Contrato and the ADR covers them.
- Frontend: standalone + signals + SignalStore; use the **generated** API client — regenerate it
  after API changes, never hand-edit it.
- Migrations: `dotnet ef migrations add <Name>` in `JobFinder.Persistence`. Show the generated
  migration to the user before applying it. A migration that drops/transforms data needs the
  Contrato level.
- No drive-by refactors outside the feature's scope. Note them as debt instead.
- Tests never hit the network.

If a test is genuinely not feasible for a slice, say so in one line and ask the user to accept it.
Never treat "no tests" as done silently.

## Step 4 — Local verification

Run `pwsh scripts/verify.ps1 -Fast` while iterating; the full `pwsh scripts/verify.ps1` before
declaring the feature built. Exit `1` → fix. Exit `2` → report what could not run; it is **not** a
pass.

## Step 5 — Amendments (only if the spec changed)

When implementation reveals the document was wrong or incomplete, and the user agrees on the fix:
- Append to section 4 *Enmiendas*: `### YYYY-MM-DD — <what changed and why> (secciones: 1/2)`.
- New rules get new IDs; a changed rule gets a new ID that `Supersedes:` the old one.
- If the amendment changes a contract or contradicts an ADR, stop and recommend `/odd-adr`.

## Step 6 — Build log and hand-off

Append to section 3 *Bitácora*:

```
### YYYY-MM-DD
- Hecho: ...
- Tests: <names> — <pass/fail>
- verify: `<exact command>` → exit N
- Falta / retomar en: ...
```

Summarize in chat: files touched, commands run with results, what is left.

## Rules

- Never `git commit`/`push` without explicit confirmation from the user.
- Never edit `docs/decisions.md` or `docs/rules/` here (ADRs → `/odd-adr`; rules are copied at
  `/odd-close`). The feature document is the only doc this skill writes.
- **Never auto-run the next skill.** Recommend `/odd-verify JF-NNN`.
