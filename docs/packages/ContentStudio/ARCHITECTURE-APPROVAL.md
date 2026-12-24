# Content Studio M3 — architecture approval checklist

> **Purpose.** Explicit owner sign-off for OD-01…OD-13 and the ADR-0018 amendments in
> [ADR-0026](../../architecture/adr/0026-content-studio-m3-architecture-amendments.md).
> Merging readiness docs ([#387](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/pull/387)) did **not** accept any
> decision. Do not treat silence, draft PRs or agent recommendations as acceptance.
>
> **2026-12-04 — owner M3.2.2B task brief** accepted OD-01 (with ADR-0026), OD-04, OD-05, the M3.2.2 portion of OD-08,
> the connection-table portion of OD-06 and the connection-audit retention portion of OD-07, plus ADR-0027 for the
> credential/egress design.
>
> **2026-12-04 — owner M3 generation architecture approval** (`harikrishna43`) accepted **OD-06**, **OD-07**,
> **OD-08**, **OD-09**, **OD-10** and **OD-13** at the full scopes recorded in
> [OWNER-DECISIONS.md](OWNER-DECISIONS.md). **OD-02**, **OD-11** and **OD-12** remain Proposed.

**Owner:** `harikrishna43`  
**How to accept:** On the architecture approval PR (or a follow-up owner comment), record each row as
`Accepted` / `Rejected` / `Deferred` / `Amended` with date. Then update
[OWNER-DECISIONS.md](OWNER-DECISIONS.md) in the **same** merge (or an immediate follow-up PR). Where an ADR is
accepted, set its Status to `Accepted` only when the owner has said so.

**Partial approval:** Implement **only** capabilities gated by Accepted rows. Tables and features remain
incremental per milestone even when the decision is Accepted.

## Recommended product direction

| Theme | Recommendation |
| --- | --- |
| Package form | Independent Umbraco 17/18 package |
| Free | Content intelligence, semantic mapping, auditing / health |
| Paid | Provider-backed generation, proposal review/apply/revert (**OD-02 still Proposed** for licence keys) |
| Providers (distribution) | **OD-14 Accepted:** independently installable `ContentStudio.AI.*` NuGets + BYOK |
| Providers (first wave) | **OD-03 Accepted:** OpenAI first; Gemini/Ollama deferred until OpenAI E2E validated |
| Credentials | Customer-owned; stored in **core**; Data Protection; fail-closed (**OD-04 Accepted**) |
| Persistence | Package-owned tables; SQL Server + SQLite (**OD-06 Accepted**) |
| Consent | Explicit site + provider connection transmission consent (**OD-05 Accepted**) |
| Permissions | Granular Content Studio policies + native node/culture checks (**OD-08 Accepted**) |
| Execution | Durable lease-based background workers (**OD-13 Accepted**) |
| Writes | Human-approved, draft-only, reversible; never auto-publish (**OD-10 Accepted**) |
| Marketing | Separate product; no mandatory coupling (**OD-12 Proposed**) |
| Cloud | No mandatory UMBFY cloud inference service |

## Checklist

| ID | Decision | Recommended | Gates | Owner status | Date / note |
| --- | --- | --- | --- | --- | --- |
| OD-01 | Accept ADR-0018 **with** [ADR-0026](../../architecture/adr/0026-content-studio-m3-architecture-amendments.md) amendments | Accept with amendments | All M3 | **Accepted** | 2026-12-04 — owner M3.2.2B task brief; with all ADR-0026 amendments |
| OD-02 | Free vs paid capability boundary | Free core; paid generation | Licence keys; M3.2+ | **Proposed** | |
| OD-03 | Initial provider packages | OpenAI, Gemini, Ollama first | M3.2.3–M3.2.5 | **Accepted** | 2026-12-04 — M3.2.3 owner brief; OpenAI ships first; Gemini/Ollama deferred |
| OD-04 | Credential storage | DP + **core** table; fail-closed | M3.2.2 | **Accepted** | 2026-12-04 — owner M3.2.2B task brief |
| OD-05 | Transmission consent | Per connection + site; versioned | M3.2.2, M3.3 | **Accepted** | 2026-12-04 — owner M3.2.2B; [CONSENT-POLICY-v1.md](CONSENT-POLICY-v1.md) |
| OD-06 | Job/proposal/mapping persistence | Package migrations; SQL Server + SQLite | M3.1–M3.6 | **Accepted** | 2026-12-04 — connections (M3.2.2B) + jobs/proposals/apply/audit/usage (M3 generation approval); incremental |
| OD-07 | Retention defaults | Short, content-minimising | M3.3, M3.6 | **Accepted** | 2026-12-04 — connection audit (M3.2.2B) + job/proposal/usage defaults (M3 generation approval) |
| OD-08 | Permissions model | Layered policies; manage mappings separate | M3.1–M3.6 | **Accepted** | 2026-12-04 — M3.2.2 policies + generation/review/apply/revert/history (M3 generation approval) |
| OD-09 | Semantic mapping persistence | Package tables; Shared contract deferred | M3.1 | **Accepted** | 2026-12-04 — owner M3 generation architecture approval |
| OD-10 | Content application | Draft-only; existing docs; per-field revert | M3.4–M3.6 | **Accepted** | 2026-12-04 — owner M3 generation architecture approval |
| OD-11 | Scoring policy | Keep `content-health-v1-provisional` | M3.5, M3.7; health still provisional | **Proposed** | |
| OD-12 | Marketing boundary | Separate product; file brief handoff | MA-001 | **Proposed** | |
| OD-13 | Background execution | Lease-based hosted worker | M3.3 | **Accepted** | 2026-12-04 — owner M3 generation architecture approval |
| OD-14 | Modular AI provider packaging | Independent `AI.*` NuGets + BYOK; Abstractions not Shared | M3.2.* | **Accepted (distribution only)** | 2026-12-03 |

## ADR-0027 (modular providers)

| Item | Owner status |
| --- | --- |
| ADR-0027 packaging + discovery + family dependency direction | **Accepted** (distribution, OD-14, 2026-12-03) |
| Credential persistence / egress design matching OD-14 + OD-04/OD-05 | **Accepted** — 2026-12-04 (M3.2.2B brief) |
| First-wave concrete provider packages (OD-03) | **Accepted** — OpenAI first (M3.2.3); Gemini/Ollama deferred until OpenAI E2E |

## ADR amendments covered by OD-01 / ADR-0026

| # | Amendment | Owner status |
| --- | --- | --- |
| 1 | Shared: two consumers + Shared→Hub→packages sequencing; no early Shared profile contract | **Accepted** (2026-12-04, with OD-01) |
| 2 | Architectural data-transmission claim only; no absolute legal “processor” claim | **Accepted** (2026-12-04, with OD-01) |
| 3 | Sanitized provider errors (scrub + length cap) | **Accepted** (2026-12-04, with OD-01) |
| 4 | Package-owned persistence (SQL Server + SQLite); no content-node config | **Accepted** (2026-12-04, with OD-01) |
| 5 | Granular authorization per verb; layered with native permissions | **Accepted** (2026-12-04, with OD-01) |
| 6 | Explicit retention requirements | **Accepted** (2026-12-04, with OD-01) |
| 7 | Durable key ring; fail-closed credentials | **Accepted** (2026-12-04, with OD-01) |
| 8 | Transmission consent + egress/SSRF; no render-path calls; no mandatory UMBFY cloud | **Accepted** (2026-12-04, with OD-01) |
| 9 | Human approval; whole-output validation; draft-only; reversible within retention | **Accepted** (2026-12-04, with OD-01) |

## Set accepted for M3.2.2 (2026-12-04)

| Accepted | Unlocks |
| --- | --- |
| OD-01 (+ ADR-0026) | Architecture baseline |
| OD-04 | Core-owned protected credential table, key-ring canary, fail-closed credential use |
| OD-05 | Per-connection, per-site consent records with policy `content-studio-transmission-consent-v1` |
| OD-06 (AI connection tables only) | Migration step `content-studio-ai-connections-v1` |
| OD-07 (connection audit only) | 12-month connection audit retention |
| OD-08 (M3.2.2 policies only) | Connection, credential, consent, test and audit policies |
| ADR-0027 (credential/egress design) | Named egress client, SSRF guard, provider discovery of connections |

## Set accepted for M3 generation (2026-12-04)

| Accepted | Unlocks |
| --- | --- |
| OD-06 (jobs / proposals / apply / audit / usage; incremental) | M3.3+ package-owned job and proposal persistence |
| OD-07 (full retention defaults) | Terminal jobs 30d; rejected/stale proposals 30d; applied values 180d→hashes; audit 12m; usage 13m; no raw prompts/responses |
| OD-08 (generation / review / apply / revert / history) | Job create/cancel/list; proposal review/apply/revert policies |
| OD-09 | Explicit mapping governance for write-capable generation |
| OD-10 | Draft-only apply and per-property revert (M3.4–M3.6) |
| OD-13 | Lease-based hosted worker; multi-node SQL Server; single-node SQLite |

**Authorised next:** M3.3 durable generation jobs (fake executors; no authored-content transmission in that PR), then
M3.4 schema-driven generation, then M3.5/M3.6 review/apply. OpenAI remains the first reference provider;
Gemini/Ollama deferred. See [DELIVERY-PLAN.md](DELIVERY-PLAN.md) and [OWNER-DECISIONS.md](OWNER-DECISIONS.md).

**Still Proposed / not authorised by this approval:** OD-02 licence feature keys; OD-11 score claims; OD-12 Marketing
product; automatic publish; mandatory external queue/cloud inference; **OD-15** Sign in with ChatGPT distribution;
**OD-16** SIWC personal binding / background rules; draft **ADR-0028**.

## M3.8 Sign in with ChatGPT / BYOAI (2026-12-05 PR A)

| Item | Recommended | Owner status | Unlocks |
| --- | --- | --- | --- |
| Feasibility doc [M3.8-SIWC-FEASIBILITY.md](M3.8-SIWC-FEASIBILITY.md) | Accept as assessment (BYOAI clarified) | **Accepted (assessment)** | Shared understanding of blockers |
| BYOAI posture | UMBFY never funds/shares AI subscriptions; licensing ≠ AI consumption | **Accepted with OD-15** | Product boundary |
| OD-15 SIWC distribution | Prefer direct install↔OpenAI; optional callback broker only if proven required | **Accepted** — 2026-12-05 M3.8B brief | PR B foundation + later C |
| OD-16 SIWC tenancy + background | Personal-by-default; multi-install isolation; unattended deny | **Accepted** — 2026-12-05 M3.8B brief | PR B–E policy |
| ADR-0028 distribution principles | Accept with OD-15/OD-16 | **Accepted (principles)** — 2026-12-05 | Direct auth; broker needs separate ADR if required |
| Provider-independent OAuth foundation | Authorised before OpenAI commercial eligibility | **Authorised** — M3.8B | Core OAuth PKCE / credentials |
| OpenAI commercial client / plan-usage allowlist | Owner submits interest form; verify multi-install redirects | **Outstanding (provider)** | Operational Continue with ChatGPT |
| Advertise ChatGPT login in Settings | Only after official integration approved | **Not authorised** | — |
| Mandatory UMBFY auth/inference cloud | Reject unless OpenAI proves callback necessity (broker only; never funds inference) | **Not authorised as mandatory** | — |
| OSS dynamic SIWC registration for NuGet hosts | Reject | **Rejected by assessment** | — |
| Shared UMBFY ChatGPT / API key | Reject | **Rejected** | — |

**Authorised next for M3.8:** OAuth foundation (PR B) under OD-15/OD-16. Do **not** advertise ChatGPT login UI or
claim commercial SIWC until OpenAI eligibility is confirmed.

## M3.9 Business & brand intelligence (2026-12-05)

| Item | Recommended | Owner status | Unlocks |
| --- | --- | --- | --- |
| OD-17 business/brand domain | Structured documents; multi-profile; site assignment; culture inheritance; revisions + audit | **Accepted** — 2026-12-05 M3.9 brief | M3.9.1 persistence/API |
| OD-18 BI permissions | Named view/manage/discovery/review policies (OD-08) | **Accepted** — 2026-12-05 M3.9 brief | M3.9.1+ controllers |
| ADR-0029 | Accept for deterministic foundations | **Accepted** — 2026-12-05 | Schema 9 |
| Design [M3.9-BUSINESS-INTELLIGENCE.md](M3.9-BUSINESS-INTELLIGENCE.md) | Accept as delivery split + contracts | **Accepted (design)** | PR A–F sequencing |
| Website extraction / AI discovery / context builder / BI UI | Later PRs B–E | **Authorised as sequence**; implement per PR | M3.9.2–M3.9.5 |
| Operational ChatGPT login / new providers / vector / crawler | Out of scope | **Not authorised** | — |
| OD-02 licence keys for BI | Still Proposed | **Not accepted** | Paid gating |

**Authorised next for M3.9:** M3.9.1 deterministic foundations (schema 9, profile CRUD, assignment, culture overrides,
named permissions). Keep ChatGPT advertising disabled; no mandatory cloud; no Starter Kit hardcoding.

## Explicit non-actions for *this* documentation approval PR

- Documentation only — no M3.3 code, migrations, APIs or worker in this PR.
- No NuGet publish, tag, deploy or merge to `develop` / `main` from this workstream without owner action.
- M3.3 implementation follows in a **separate** PR after this approval PR is merged to
  `feature/ai-content-automation`.
