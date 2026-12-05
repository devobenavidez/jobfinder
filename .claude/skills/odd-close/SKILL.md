---
name: odd-close
description: Closes a JobFinder backlog item (JF-NNN) — writes the closure as implemented / verified / pending, copies the feature's rules into docs/rules/<module>.md, updates the backlog, and prunes the oldest tech debt. Use after /odd-verify is green.
---

# odd-close

**Usage:** `/odd-close JF-NNN`

Closing records **what is true**, not what was intended. Spanish for all output.

---

## Preconditions

1. The last `/odd-verify` for this item in the conversation was green, **or** run
   `pwsh scripts/verify.ps1` now and require exit `0`. Exit `2` blocks closing: say what is missing.
2. Inline items (no document) can be closed too: skip Steps 2 and 3.

## Step 1 — Classify the truth

From the document, the build log, the diff and the test run:

- **Implementado:** what the work delivered, one line per behavior.
- **Verificado:** each rule with its test name and that it passed, plus the verify command and
  exit code.
- **Pendiente:** rules without a test, unmet acceptance criteria, known gaps. **Every pending item
  gets a `TD-NNN` (debt) or a new `JF-NNN` (follow-up)** — never a bare note.

An item may close with pending work, but only if it is written down with an ID.

## Step 2 — Rules to the module files

For each rule in the document (sections 1 and 4), add or update it in `docs/rules/<module>.md`
using the format in `docs/rules/README.md`: ID, title, text, `Feature:`, `Test:`, `Supersedes:`.
A superseded rule gets `[DEPRECATED] YYYY-MM-DD → <new ID>` in its title. Never delete or renumber.

## Step 3 — Document

Fill section 5 *Cierre* and set `Estado: Cerrado`. Leave the document where it is.

## Step 4 — Backlog and debt

- `docs/backlog.md`: the item's row → `cerrado (YYYY-MM-DD)`. Add rows for any new `JF-NNN`.
- New debt → rows in *Deuda* with the next `TD-NNN`, origin `JF-NNN`.
- **Pruning:** show the 3 oldest open debt rows and ask the user, one by one: mantener /
  descartar (motivo) / cerrar (ya no aplica). Closed or discarded rows stay with their state; IDs
  are never reused.

## Step 5 — Report and commit offer

Show the *Cierre* block. Ask whether to commit; only on explicit yes, commit with
`JF-NNN: <title>` and the files of this item.

## Rules

- Never mark verified something that did not run in this session or in the cited verify.
- **Never auto-run the next skill.** Suggest the next backlog item whose dependencies are now closed.
