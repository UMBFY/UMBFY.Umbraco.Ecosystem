# Content Studio M3 — architecture approval checklist

> **Purpose.** Explicit owner sign-off for OD-01…OD-13 and the ADR-0018 amendments in
> [ADR-0019](../../architecture/adr/0019-content-studio-m3-architecture-amendments.md).
> Merging readiness docs ([#387](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/pull/387)) did **not** accept any
> decision. Do not treat silence, draft PRs or agent recommendations as acceptance.
>
> **2026-12-04 — owner M3.2.2B task brief** accepted OD-01 (with ADR-0019), OD-04, OD-05, the M3.2.2 portion of OD-08,
> the connection-table portion of OD-06 and the connection-audit retention portion of OD-07, plus ADR-0020 for the
> credential/egress design. It explicitly did **not** accept OD-02, OD-03 or OD-10…OD-13, and did not authorise
> concrete provider packages or transmission of authored content.

**Owner:** `harikrishna43`  
**How to accept:** On the architecture approval PR (or a follow-up owner comment), record each row as
`Accepted` / `Rejected` / `Deferred` / `Amended` with date. Then update
[OWNER-DECISIONS.md](OWNER-DECISIONS.md) in the **same** merge (or an immediate follow-up PR). Where an ADR is
accepted, set its Status to `Accepted` only when the owner has said so.

**Partial approval:** Implement **only** capabilities gated by Accepted rows. Example: accepting OD-01, OD-08, OD-09
and the mapping portion of OD-06 may unlock M3.1 semantic mapping; it does **not** unlock providers (OD-03/04/05) or
generation jobs (OD-13).

## Recommended product direction (for review — not auto-approved)

| Theme | Recommendation |
| --- | --- |
| Package form | Independent Umbraco 17/18 package |
| Free | Content intelligence, semantic mapping, auditing / health |
| Paid | Provider-backed generation, proposal review/apply/revert |
| Providers (distribution) | **OD-14 Accepted:** independently installable `ContentStudio.AI.*` NuGets + BYOK |
| Providers (first wave) | **OD-03 Accepted:** OpenAI, Gemini, Ollama (OpenAI first PR) |
| Credentials | Customer-owned; stored in **core**; Data Protection; fail-closed (**OD-04 Accepted 2026-12-04**) |
| Persistence | Package-owned tables; SQL Server + SQLite |
| Consent | Explicit site + provider connection transmission consent |
| Permissions | Granular Content Studio policies + native node/culture checks |
| Execution | Durable lease-based background workers |
| Writes | Human-approved, draft-only, reversible; never auto-publish |
| Marketing | Separate product; no mandatory coupling |
| Cloud | No mandatory UMBFY cloud inference service |

## Checklist

| ID | Decision | Recommended | Gates | Owner status | Date / note |
| --- | --- | --- | --- | --- | --- |
| OD-01 | Accept ADR-0018 **with** [ADR-0019](../../architecture/adr/0019-content-studio-m3-architecture-amendments.md) amendments | Accept with amendments | All M3 | **Accepted** | 2026-12-04 — owner M3.2.2B task brief; with all ADR-0019 amendments |
| OD-02 | Free vs paid capability boundary | Free core; paid generation | Licence keys; M3.2+ | **Proposed** | |
| OD-03 | Initial provider packages | OpenAI, Gemini, Ollama first | M3.2.3–M3.2.5 | **Accepted** | 2026-12-04 — M3.2.3 owner brief; OpenAI ships first |
| OD-04 | Credential storage | DP + **core** table; fail-closed | M3.2.2 | **Accepted** | 2026-12-04 — owner M3.2.2B task brief; see [DATA-PROTECTION-RUNBOOK.md](DATA-PROTECTION-RUNBOOK.md) |
| OD-05 | Transmission consent | Per connection + site; versioned | M3.2.2, M3.3 | **Accepted** | 2026-12-04 — owner M3.2.2B task brief; wording [CONSENT-POLICY-v1.md](CONSENT-POLICY-v1.md) |
| OD-06 | Job/proposal/mapping persistence | Package migrations; SQL Server + SQLite | M3.1 (mapping tables), M3.3 | **Accepted (AI connection tables only)** | 2026-12-04 — job/proposal tables still Proposed |
| OD-07 | Retention defaults | Short, content-minimising | M3.3, M3.6; mapping audit retention as approved | **Accepted (connection audit retention only)** | 2026-12-04 — 12 months; other retention still Proposed |
| OD-08 | Permissions model | Layered policies; manage mappings separate | M3.1–M3.6 | **Accepted (M3.2.2 policies only)** | 2026-12-04 — connection/credential/consent/test/audit policies; generation verbs still Proposed |
| OD-09 | Semantic mapping persistence | Package tables; Shared contract deferred | M3.1 | **Proposed** | |
| OD-10 | Content application | Draft-only; existing docs; per-field revert | M3.4–M3.6 | **Proposed** | |
| OD-11 | Scoring policy | Keep `content-health-v1-provisional` | M3.5, M3.7; health still provisional | **Proposed** | |
| OD-12 | Marketing boundary | Separate product; file brief handoff | MA-001 | **Proposed** | |
| OD-13 | Background execution | Lease-based hosted worker | M3.3 | **Proposed** | |
| OD-14 | Modular AI provider packaging | Independent `AI.*` NuGets + BYOK; Abstractions not Shared | M3.2.* | **Accepted (distribution only)** | 2026-12-03 |

## ADR-0020 (modular providers)

| Item | Owner status |
| --- | --- |
| ADR-0020 packaging + discovery + family dependency direction | **Accepted** (distribution, OD-14, 2026-12-03) |
| Credential persistence / egress design matching OD-14 + OD-04/OD-05 | **Accepted** — 2026-12-04 (M3.2.2B brief) |
| First-wave concrete provider packages (OD-03) | **Accepted** — OpenAI first (M3.2.3); Gemini/Ollama follow-on PRs |

## ADR amendments covered by OD-01 / ADR-0019

Confirm each amendment when accepting OD-01:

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

## Minimum set to authorise M3.1 (semantic mapping only)

When the owner is ready for implementation Phase B **without** providers or generation:

| Required | Why |
| --- | --- |
| OD-01 (+ ADR-0019) | Architecture baseline |
| OD-08 | Mapping manage/read policies |
| OD-09 | Persistent mappings + Shared deferred |
| OD-06 (mapping/audit tables only) or explicit note that mapping persistence is approved under OD-09 | Package-owned storage |
| OD-07 as it applies to **mapping audit** retention (or Deferred with a temporary default recorded) | Audit lifecycle |

**Not required for M3.1:** OD-03, OD-04, OD-05, OD-10, OD-13 (and full job/proposal schema under OD-06).

**Still provisional after M3.1:** OD-11 scoring policy — mapping may change coverage; do not present scores as certified.

## Set accepted for M3.2.2 (2026-12-04)

| Accepted | Unlocks |
| --- | --- |
| OD-01 (+ ADR-0019) | Architecture baseline |
| OD-04 | Core-owned protected credential table, key-ring canary, fail-closed credential use |
| OD-05 | Per-connection, per-site consent records with policy `content-studio-transmission-consent-v1` |
| OD-06 (AI connection tables only) | Migration step `content-studio-ai-connections-v1` |
| OD-07 (connection audit only) | 12-month connection audit retention |
| OD-08 (M3.2.2 policies only) | Connection, credential, consent, test and audit policies |
| ADR-0020 (credential/egress design) | Named egress client, SSRF guard, provider discovery of connections |

**Authorised for M3.2.3:** concrete OpenAI provider package (OD-03 Accepted; Gemini/Ollama follow-on PRs).

**2026-12-04 OpenAI E2E brief:** Prioritize OpenAI end-to-end validation and generation milestones; temporarily defer
Gemini/Ollama/other providers. **PR A** (fixtures + OpenAI lifecycle validation) is authorised. **PR B/C/D**
(jobs / generation / AI Studio workspace) remain blocked until OD-06 (jobs), OD-07 (job retention), OD-08 generation
verbs, OD-10 and OD-13 (as applicable) are Accepted. See [DELIVERY-PLAN.md](DELIVERY-PLAN.md).

**Still not authorised:** licence gating (OD-02), transmission of authored content, jobs/proposals (OD-06/OD-13),
content application (OD-10) and score claims (OD-11). Gate report: [M3-2-2-GATE.md](M3-2-2-GATE.md).

## Explicit non-actions until acceptance

- No M3.1 code, migrations, Management write APIs or Settings UI on this approval PR.
- No marking ADR-0018 / ADR-0019 / OD-* as `Accepted` without owner text.
- No NuGet publish, tag, deploy or merge to `develop` / `main` from this workstream without owner action.
- No GitHub issues marked `Ready` for M3.1 until the minimum set above is Accepted and merged to
  `feature/ai-content-automation`.
