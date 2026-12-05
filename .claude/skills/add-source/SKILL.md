---
name: add-source
description: Adds a new job source connector to JobFinder that fits the existing IJobSource contract — checks terms of use, probes the API once, records a fixture, maps fields to JobPosting, implements the adapter on the right base class, and passes the shared contract test suite. Use when the user wants to integrate a job board, aggregator or ATS (e.g. "agrega Jobicy", "integra Lever").
---

# add-source

**Usage:** `/add-source <source-name>`

A source is an adapter at the edge (ADR-002). Adding one must not touch `Modules` or
`Sources.Abstractions`. If it needs to, it is **Contrato** level: stop and route to `/odd-start`.
Spanish for user-facing text.

---

## Preconditions

- `src/JobFinder.Sources.Abstractions` and `tests/JobFinder.Sources.ContractTests` exist (JF-002).
  If not, stop: the contract must exist before any adapter.
- `docs/sources.md` has no `integrada` row for this source. If `descartada`, show the reason and
  ask before continuing.

## Step 1 — Terms first

Find the official API documentation and terms of use (web search; prefer the provider's own
pages). Record: endpoint(s), auth (none / free key / paid), rate limits, attribution requirements,
restrictions on use or display. **Stop** if the terms forbid this use (personal, local job search)
or if the only access is scraping against the terms — report and mark the row `descartada` with
the reason, after the user agrees.

## Step 2 — Probe once, record a fixture

- **One** live request with realistic query parameters (e.g. `.net`, `angular`), generic
  User-Agent, no personal data. Respect the rate limit — Remotive allows ~4 calls/day.
- If a key is needed, ask the user to store it with `dotnet user-secrets` (never in files you
  write). Do not ask them to paste it in chat.
- Save a trimmed fixture (3–5 postings, realistic, including one with missing optional fields if
  the response has one) at `tests/JobFinder.Sources.ContractTests/Fixtures/<source-id>/search.json`.
  Also save an empty-result fixture if the API has a distinct empty shape.

## Step 3 — Mapping table (show it before coding)

| JobPosting field | Source field | Transformation | If missing |
|---|---|---|---|

Rules (authority: `docs/architecture.md` §2):
- `ApplyUrl` = where one applies; direct ATS form preferred, aggregator page goes to `DetailUrl`.
- Countries → ISO alfa-2; regions → closed vocabulary. Unknown ⇒ empty, **never guessed**.
- Salary only when the source gives numbers; keep the currency.
- `ExternalId` stable across calls (source's own ID, not the URL if the URL carries tracking).

Ask the user to confirm the table.

## Step 4 — Implement

- Pick the base: `JsonApiSource<TResponse>` (keyword APIs), `AtsSource<TSettings>` (per-company
  boards), or `IJobSource` directly only if neither fits (say why).
- Folder `src/JobFinder.Sources/<PascalName>/`: `<Name>Source.cs`, response DTOs, settings type if
  any. `SourceDescriptor` with `Id` = kebab-case id, `RateLimit` and `Attribution` from Step 1.
- No registration code: sources are discovered by assembly scanning.

## Step 5 — Tests

- `tests/JobFinder.Sources.ContractTests/<PascalName>SourceContractTests.cs` inheriting
  `JobSourceContractTests<<Name>Source>` pointing at the fixtures.
- Add source-specific tests only for non-obvious mapping decisions (country parsing, ATS vs
  aggregator URL). If a mapping decision is a new rule, give it an `SRC-NNN` ID and name the test
  after it; it is copied to `docs/rules/sources.md` here (sources have no feature document).
- Run `pwsh scripts/verify.ps1 -Fast`, then full. Exit `2` is not a pass.

## Step 6 — Record

Update the row in `docs/sources.md`: `integrada`, verification date, terms. If the backlog item
(e.g. JF-003) covers several sources, add a line to its *Bitácora* if it has a document, otherwise
note progress in the backlog row.

## Rules

- Tests never hit the network; only the single probe in Step 2 does.
- Never commit without explicit confirmation.
- **Never auto-run the next skill.** Recommend `/odd-verify` and, when the item's sources are all
  done, `/odd-close JF-NNN`.
