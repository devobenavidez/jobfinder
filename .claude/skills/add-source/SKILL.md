---
name: add-source
description: Adds a new job source connector to JobFinder that fits the existing IJobSource contract — checks terms of use, probes the API once, records a fixture, maps fields to JobPosting, implements the adapter on the right base class, and passes the shared contract test suite. Use when the user wants to integrate a job board, aggregator or ATS (e.g. "agrega Jobicy", "integra Lever").
---

# add-source

**Usage:** `/add-source <source-name>`

A source is an adapter at the edge (ADR-002). Adding one must not touch `Modules` or
`Sources.Abstractions`. If it needs to, it is **Contrato** level: stop and route to `/odd-start`.
Spanish for user-facing text.

Read first: `docs/rules/sources.md` (SRC-001…SRC-012 and the accepted limits of SRC-005),
`docs/architecture.md` §2, and the source's row in `docs/sources.md`.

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

## Step 2 — Probe once, record fixtures

- **One** live request with realistic query parameters (e.g. `.net`, `angular`), User-Agent
  `JobFinder/0.1`, no personal data (no email, name or username anywhere in the request). Respect
  the rate limit — Remotive allows ~4 calls/day.
- If a key is needed, ask the user to store it with `dotnet user-secrets` (never in files you
  write). Do not ask them to paste it in chat.
- Fixtures go in `tests/JobFinder.Sources.ContractTests/Fixtures/<source-id>/` (copied to the
  output by the existing `Fixtures\**\*` glob). The suite reads exactly these names:
  - `ok.json` — the **real** response, trimmed to 3–5 postings, otherwise unedited (keep the HTML,
    entities and odd fields as they came). Include one posting with missing optional fields if the
    response has one.
  - `empty.json` — the API's real empty shape (from the docs or the same probe with an impossible
    query only if that does not cost a second call against a tight limit; otherwise build it from
    the documented shape and say so).
  - `malformed.json` — broken JSON or a wrong shape; it must make the source throw
    `SourceResponseException`.

## Step 3 — Mapping table (show it before coding)

| JobPosting field | Source field | Transformation | If missing |
|---|---|---|---|

Rules (authority: `docs/rules/sources.md`, `docs/architecture.md` §2):
- **Apply URL: always `ApplyLinks.Choose(directAtsUrl, boardPageUrl)`** — never pick by hand. It
  prefers the direct ATS form, keeps the board page as `DetailUrl`, and swaps them when the direct
  one is `http` and the board page `https` (SRC-002).
- **`ExternalId`:** stable across calls (the source's own ID, not a URL with tracking). **In ATS
  sources it includes the board** (`$"{board}:{id}"`), because IDs are only unique per board.
- **Description:** pass it as it comes (HTML or text). The base class converts it (SRC-005); do not
  strip or decode in the adapter. Same for title and company.
- Countries → ISO alfa-2; regions → closed vocabulary (`Regions`). Unknown ⇒ empty, **never
  guessed** (SRC-001). Enum values only when the source states them; otherwise `Unknown`.
- Salary only when the source gives numbers; keep the currency.

Ask the user to confirm the table.

## Step 4 — Implement

- Pick the base:
  - `JsonApiSource<TResponse>` (keyword APIs): implement `BuildRequest(SourceQuery)` and
    `Map(TResponse)`;
  - `AtsSource<TSettings, TResponse>` (per-company boards, `TSettings : IHasCompanyBoards`):
    implement `BuildRequest(string board, SourceQuery)` and `Map(TResponse, string board)`;
  - `IJobSource` directly only if neither fits — say why; that likely means Contrato level.
- Constructor takes only `SourceDependencies` and passes it to the base. **Never** inject
  `IHttpClientFactory`, `HttpClient` or a handler: the base does all HTTP
  (`SRC_010_sources_cannot_receive_their_own_http_client` fails otherwise).
- Folder `src/JobFinder.Sources/<PascalName>/`: `<Name>Source.cs`, response DTOs, settings type if
  any.
- `SourceDescriptor`: `Id` = the kebab-case id of the `docs/sources.md` row (the catalog test
  `SRC_009_every_source_is_in_catalog` checks it); `RateLimit` at or below the terms from Step 1;
  `Attribution` when the terms require it.
- No registration code: sources are discovered by assembly scanning (SRC-012).

## Step 5 — Tests

- Add a class to `tests/JobFinder.Sources.ContractTests/Contract/` inheriting
  `JobSourceContractTests<<Name>Source>` (see `FakeSourcesContractTests.cs`):
  - `SourceId` → the source id (fixture folder);
  - `ExpectedPostingsInOkFixture` → valid postings in `ok.json`; none may be lost (SRC-008);
  - `RequiresAttribution` → `true` when the terms require it;
  - `Query` → for ATS sources, the boards in `Settings`.
- **Mandatory: `SRC_001_<source>_…`** on `ok.json` — the suite has no generic SRC-001 check, so
  each source proves its own: a posting lacking location/salary/seniority/mode keeps them
  empty/`Unknown`, and a posting that states them maps them correctly.
- Add more source-specific tests only for non-obvious mapping decisions (country parsing, ATS vs
  aggregator URL). If a mapping decision is a new rule, give it the next free `SRC-NNN` ID (highest
  in `docs/rules/sources.md` + 1), name the test after it and add the rule to that file here
  (sources have no feature document).
- If the real fixture trips one of SRC-005's accepted limits, report it to the user; do not edit
  the fixture to hide it.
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
