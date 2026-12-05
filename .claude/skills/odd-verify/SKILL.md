---
name: odd-verify
description: Verification gate for JobFinder work — runs scripts/verify.ps1, checks rule-to-test traceability and the invariants of CLAUDE.md against the diff, and for Contrato-level work launches an independent reviewer subagent. Read-only: reports, does not fix. Use after /odd-build or after any Inline change, before committing.
---

# odd-verify

**Usage:** `/odd-verify [JF-NNN]` — without an ID, verifies the current working-tree changes as Inline.

Read-only gate. You report; you do not change code or docs unless the user explicitly asks in this
session to fix a specific failure. Report in **Spanish**.

---

## Step 1 — Scope

- With `JF-NNN`: read the feature document (level, rules, *Plan de tests*, *Enmiendas*).
- Without: the level is Inline; the scope is the current diff.
- Get the diff: `git status` + `git diff` (and `git diff --staged`). If the folder is not a git
  repo yet, say so and review the files the last build-log entry lists.

## Step 2 — Gate

Run `pwsh scripts/verify.ps1` (full, not `-Fast`). Record the exact command and exit code.
- `0` → continue.
- `1` → report the failures (test names + messages, build errors) and **stop**.
- `2` → report what could not be verified (Docker off, missing tool…). The verdict is **"no
  verificado"**, never a pass. Continue the checklist but the final verdict cannot be green.

## Step 3 — Checklist (Pass / Fail / N/A + one-line note)

- [ ] **Rule → test:** every rule in the document (sections 1 and 4) has a test whose name starts
      with its ID (`grep -r "APP_003_" tests src/JobFinder.Web`) and that test ran in Step 2.
- [ ] **Acceptance criteria:** each one is met by code or test you can point to.
- [ ] **Scope:** no changes outside the feature's modules except those the document names.
- [ ] **Boundaries (ADR-002):** `Modules` does not reference concrete `Sources`; no `HttpClient`
      constructed by hand in sources; generated API client not hand-edited.
- [ ] **Sources:** any touched source still passes the contract suite and its `SourceDescriptor`
      matches `docs/sources.md` (rate limit, attribution).
- [ ] **User data:** nothing archives/deletes applications without an explicit user action.
- [ ] **Migrations:** none, or listed in the document; destructive ones only under Contrato.
- [ ] **Secrets:** no keys, tokens or connection strings with passwords in tracked files.
- [ ] **Agent bridge:** prompt output deterministic (same input → same hash) and results validated
      against the schema, if touched.

## Step 4 — Independent review (Contrato level only)

Launch **one** subagent (Agent tool, `general-purpose`) with a self-contained prompt: the feature
document path, the ADRs it cites, `docs/architecture.md` §2–3, and the diff. Ask it to look only
for: contract breaks, data loss, determinism holes, schema-validation gaps, and rules without a
real test. It reports findings; it does not edit. Merge its findings into the report, marking
which ones you confirmed by reading the code.

Do not launch reviewers for Feature or Inline work — the reason has to be nameable (ADR-001).

## Step 5 — Report

```
## Verificación — JF-NNN (Nivel)
**Veredicto:** listo para commit | no listo | no verificado
**Comando:** `pwsh scripts/verify.ps1` → exit N
**Checklist:** (tabla)
**Hallazgos:** bloqueantes / advertencias / sugerencias
**Reglas sin test:** ...
```

## Rules

- Never commit or push. If the verdict is green, ask whether the user wants a commit; only then
  commit, with a message referencing `JF-NNN`.
- **Never auto-run the next skill.** Recommend `/odd-close JF-NNN` when green.
