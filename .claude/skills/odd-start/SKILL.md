---
name: odd-start
description: Starts a piece of JobFinder work. Assigns the ceremony level (Explorar / Inline / Feature / Contrato) from three questions, and for Feature or Contrato writes the single feature document docs/features/JF-NNN-<slug>.md (requirements verbatim + short design + test plan). Use when the user wants to start a backlog item (JF-NNN) or a new idea that is not trivially small.
---

# odd-start

**Usage:** `/odd-start [JF-NNN | free-text idea]`

You open a unit of work and decide **how much ceremony it gets**. You do not write production code.
All user-facing text and the document are in **Spanish**.

Read first: `CLAUDE.md` (levels + invariants), `docs/backlog.md`, and — only the parts the work
touches — `docs/architecture.md`, `docs/decisions.md`, `docs/rules/<module>.md`, `docs/sources.md`.

---

## Step 1 — Identify the work

- If `$ARGUMENTS` is a `JF-NNN`: read its row in `docs/backlog.md`. If `docs/features/JF-NNN-*.md`
  already exists, **stop** and suggest `/odd-build JF-NNN` (or reopening the doc if it is Cerrado).
- If it is free text: find the next free `JF-NNN` (highest ID in the backlog + 1; never reuse) and
  propose a backlog row. Do not write it until Step 5.
- Check `docs/backlog.md` → *Deuda*: list any `TD-NNN` touching the same module and ask if it is
  absorbed here.

## Step 2 — Ceremony level

Ask the three questions **one at a time**, proposing your own answer from what you already know so
the user only confirms or corrects:

1. **Entendimiento** — can it be described precisely without investigating?
2. **Riesgo** — what breaks if it goes wrong? Name it.
3. **Resumibilidad** — could it be resumed tomorrow from the diff alone?

Mapping (see `CLAUDE.md`):
- Any of these risks ⇒ **Contrato**: changes `Sources.Abstractions` (IJobSource, JobPosting,
  SourceDescriptor, contract suite), changes an agent JSON schema or prompt template version,
  touches stored application data destructively, a destructive migration, or a source's terms.
- Not understood, or more than one session ⇒ **Feature**.
- Understood + bounded risk + resumable from diff ⇒ **Inline**.
- Just a question ⇒ **Explorar**.

**When in doubt, go up a level.** State the level with a one-line reason and let the user confirm.

- **Explorar:** answer the question, no artifacts. Stop.
- **Inline:** do not create a document. Tell the user the work can go straight to implementation
  with tests, then `/odd-verify`. If it is a backlog item, it is closed by `/odd-close JF-NNN`
  (which accepts Inline items without a document). Stop.
- **Adding a source that fits the current contract:** route to `/add-source <name>`. Stop.
- **Feature / Contrato:** continue.

## Step 3 — Capture what was asked (section 1)

Short interview, **one question at a time**, only for what is not already known from the
conversation or the backlog row:

- Problem (one sentence) and expected behavior in usage terms.
- Rules: each concrete behavior the system must enforce becomes a rule with a new permanent ID
  (`SRC/PRF/JOB/APP/AGT-NNN`; next free number = highest in `docs/rules/<module>.md` **and** in open
  feature docs + 1). Write the rule in the user's words.
- Acceptance criteria, out of scope.
- Do not suggest solutions while capturing; record. Unresolved questions go to *Dudas abiertas*.

## Step 4 — Short design (section 2)

Only what `docs/architecture.md` does not already answer: approach (one paragraph), API surface,
data changes (flag destructive migrations ⇒ Contrato), **test plan mapping every rule to a test
name** (`APP_003_...`), risks. No code blocks beyond signatures that matter.

If the design contradicts an ADR or needs a new decision ⇒ the level is at least **Contrato**;
note "ADR requerido" in *Riesgos* and recommend `/odd-adr` before building.

## Step 5 — Write

1. `docs/features/JF-NNN-<slug>.md` from `docs/templates/feature.md` (slug: max 4 words,
   kebab-case, Spanish). Fill `Nivel` with its reason. `Estado: Listo` only if *Dudas abiertas* is
   empty; otherwise `En diseño`.
2. Add or update the row in `docs/backlog.md` (level confirmed, `en diseño` / `listo`).
3. Show the user the document path and a 3–5 line summary. Ask if it reflects what they want;
   apply corrections and re-confirm. Do not finish until they confirm.

## Rules

- One question at a time. Never dump a questionnaire.
- Never write production code or tests here.
- Never renumber or reuse an ID.
- **Never auto-run the next skill.** Recommend: `/odd-adr` (if flagged) → `/odd-build JF-NNN`.
