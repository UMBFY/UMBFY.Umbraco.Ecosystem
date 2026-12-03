# Content Studio M3 — architecture approval checklist

> **Purpose.** Explicit owner sign-off for OD-01…OD-13 and the ADR-0018 amendments in
> [ADR-0019](../../architecture/adr/0019-content-studio-m3-architecture-amendments.md).
> Merging readiness docs ([#387](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/pull/387)) did **not** accept any
> decision. Do not treat silence, draft PRs or agent recommendations as acceptance.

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
| Providers (first wave) | Proposed: OpenAI, Gemini, Ollama packages (OD-03 still Proposed) |
| Credentials | Customer-owned; stored in **core**; Data Protection; fail-closed (OD-04 still Proposed) |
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
| OD-01 | Accept ADR-0018 **with** [ADR-0019](../../architecture/adr/0019-content-studio-m3-architecture-amendments.md) amendments | Accept with amendments | All M3 | **Proposed** | |
| OD-02 | Free vs paid capability boundary | Free core; paid generation | Licence keys; M3.2+ | **Proposed** | |
| OD-03 | Initial provider packages | OpenAI, Gemini, Ollama first | M3.2.3–M3.2.5 | **Proposed** | |
| OD-04 | Credential storage | DP + **core** table; fail-closed | M3.2.2 | **Proposed** | |
| OD-05 | Transmission consent | Per connection + site; versioned | M3.2.2, M3.3 | **Proposed** | |
| OD-06 | Job/proposal/mapping persistence | Package migrations; SQL Server + SQLite | M3.1 (mapping tables), M3.3 | **Proposed** | |
| OD-07 | Retention defaults | Short, content-minimising | M3.3, M3.6; mapping audit retention as approved | **Proposed** | |
| OD-08 | Permissions model | Layered policies; manage mappings separate | M3.1–M3.6 | **Proposed** | |
| OD-09 | Semantic mapping persistence | Package tables; Shared contract deferred | M3.1 | **Proposed** | |
| OD-10 | Content application | Draft-only; existing docs; per-field revert | M3.4–M3.6 | **Proposed** | |
| OD-11 | Scoring policy | Keep `content-health-v1-provisional` | M3.5, M3.7; health still provisional | **Proposed** | |
| OD-12 | Marketing boundary | Separate product; file brief handoff | MA-001 | **Proposed** | |
| OD-13 | Background execution | Lease-based hosted worker | M3.3 | **Proposed** | |
| OD-14 | Modular AI provider packaging | Independent `AI.*` NuGets + BYOK; Abstractions not Shared | M3.2.* | **Accepted (distribution only)** | 2026-12-03 |

## ADR-0020 (modular providers)

| Item | Owner status |
| --- | --- |
| ADR-0020 packaging + discovery + family dependency direction | **Proposed** for full ADR acceptance; distribution facts match OD-14 Accepted |
| Credential persistence / egress implementation | Still gated by OD-04 / OD-05 |

## ADR amendments covered by OD-01 / ADR-0019

Confirm each amendment when accepting OD-01:

| # | Amendment | Owner status |
| --- | --- | --- |
| 1 | Shared: two consumers + Shared→Hub→packages sequencing; no early Shared profile contract | **Proposed** |
| 2 | Architectural data-transmission claim only; no absolute legal “processor” claim | **Proposed** |
| 3 | Sanitized provider errors (scrub + length cap) | **Proposed** |
| 4 | Package-owned persistence (SQL Server + SQLite); no content-node config | **Proposed** |
| 5 | Granular authorization per verb; layered with native permissions | **Proposed** |
| 6 | Explicit retention requirements | **Proposed** |
| 7 | Durable key ring; fail-closed credentials | **Proposed** |
| 8 | Transmission consent + egress/SSRF; no render-path calls; no mandatory UMBFY cloud | **Proposed** |
| 9 | Human approval; whole-output validation; draft-only; reversible within retention | **Proposed** |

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

## Explicit non-actions until acceptance

- No M3.1 code, migrations, Management write APIs or Settings UI on this approval PR.
- No marking ADR-0018 / ADR-0019 / OD-* as `Accepted` without owner text.
- No NuGet publish, tag, deploy or merge to `develop` / `main` from this workstream without owner action.
- No GitHub issues marked `Ready` for M3.1 until the minimum set above is Accepted and merged to
  `feature/ai-content-automation`.
