---
name: odd-adr
description: Records an architecture decision in docs/decisions.md as ADR-NNN with explicit supersession, and links it from the feature document. Use when a feature changes a contract (sources, agent schema), contradicts an existing ADR, or makes a decision someone would later ask "why?" about.
---

# odd-adr

**Usage:** `/odd-adr [JF-NNN] <short title>`

An ADR records **why**. It belongs to the work that produced it; there are no ADRs without a reason
in a feature, except foundational ones. Spanish for the content.

## Step 1 — Is it really an ADR?

Yes if at least one holds: it changes `Sources.Abstractions` or the agent bridge contract/schema;
it contradicts or replaces an existing ADR; it picks between real alternatives with lasting
consequences (library, storage, boundary). Otherwise it is a line in the feature design — say so
and stop.

## Step 2 — Read the existing decisions

Read `docs/decisions.md` fully (it is small). Find ADRs this one touches. If it contradicts one,
the new ADR **must** supersede it — a silent contradiction is a bug.

## Step 3 — Capture (one question at a time)

Context, decision, alternatives with the reason each was discarded, consequences (trade-offs and
debt). Propose drafts from the conversation so the user confirms rather than writes.

## Step 4 — Write

1. Append to `docs/decisions.md` with the next `ADR-NNN` (format at the top of that file).
2. If it supersedes: add `Supersedes: ADR-XXX` to the new one and change the old one's status to
   `superseded by ADR-NNN`. Both sides, same edit.
3. If there is a feature: add the ADR to its `ADRs:` line and, if the decision changed sections
   1–2, append an *Enmiendas* entry pointing to the ADR.
4. If the decision changes `docs/architecture.md`, update the affected section in the same change
   and mention the ADR there.

## Rules

- Never delete or renumber an ADR.
- **Never auto-run the next skill.** Recommend returning to `/odd-build JF-NNN`.
