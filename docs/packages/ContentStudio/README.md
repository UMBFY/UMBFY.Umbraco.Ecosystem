# ContentStudio: planning hub

**Status:** Architecture and delivery proposal. **M0, M1 and M2 have shipped** on the integration branch
`feature/ai-content-automation` (package `0.3.0`, not yet published to NuGet) at
[`src/Extensions/ContentStudio`](../../../src/Extensions/ContentStudio/README.md): Hub registration, schema discovery,
property capability classification, Block Grid/List introspection, permission-scoped inventory, read-only content
health and editorial SEO findings with **provisional** scoring (owner approval pending), and a Content-section dashboard
(Overview / All content / Health & SEO / Schema) plus a document workspace view. There are still **no proposals, AI
providers, credentials, persistence, background jobs or content writes**.

**M3 is partially accepted.** On 2026-12-04 the owner accepted ADR-0018 (with the ADR-0026 amendments), ADR-0027 and
OD-01, OD-04, OD-05 plus the M3.2.2 portions of OD-06, OD-07 and OD-08 (see [M3-2-2-GATE.md](M3-2-2-GATE.md)). M3.2.2B
(package `0.3.4`, backend only) adds secure AI connection records, write-only credentials, transmission consent and the
egress policy. OD-03 is Accepted (OpenAI first provider package). OD-02 and OD-10…OD-13 remain Proposed: orchestration
still does not transmit authored content or write CMS content.

**Product:** `UMBFY.Umbraco.ContentStudio`, an independently installable Umbraco 17/18 backoffice package that helps teams understand, improve, create and review website content. It must work with any site's content types. Starter Kit integration improves guidance but is not required.

**Decision baseline:** [ADR-0018](../../architecture/adr/0018-content-generation-schema-driven-byok.md), [ADR-0002](../../architecture/adr/0002-dependency-boundaries.md), [ADR-0003](../../architecture/adr/0003-umbraco-17-18-dual-channel.md), [ADR-0015](../../architecture/adr/0015-render-path-no-external-calls.md). ADR-0018 was Accepted on 2026-12-04 together with the ADR-0026 amendments; individual owner decisions still gate each M3 slice. This plan does not override those ADRs.

| Document | Purpose |
| --- | --- |
| [ARCHITECTURE.md](ARCHITECTURE.md) | Boundaries, data contracts, Block Grid selection, proposal engine, security and integration |
| [CONTENT-REQUESTS.md](CONTENT-REQUESTS.md) | Asking for text or translations from a page: queue, priority, messages, limits |
| [AI-CONNECTORS.md](AI-CONNECTORS.md) | Connecting AI services, choosing models for each kind of work, and what happens at a limit |
| [LICENSING.md](LICENSING.md) | Plans, features and limits, how pages are counted, and what is sent to UMBFY |
| [BACKOFFICE-UX.md](BACKOFFICE-UX.md) | All-pages, page workspace, scoring and review wireframes |
| [DELIVERY-PLAN.md](DELIVERY-PLAN.md) | Progressive milestones, dependencies, release gates and deferred scope |
| [ISSUE-BACKLOG.md](ISSUE-BACKLOG.md) | Small, agent-ready tasks with acceptance tests and prerequisites |
| [QA-TEST-PLAN.md](QA-TEST-PLAN.md) | Quality matrix, adversarial cases, evidence and release acceptance |
| [ENGINEERING-RUNBOOK.md](ENGINEERING-RUNBOOK.md) | Current CLI onboarding, issue handoff, independent CI and guarded execution |

**M3 documents (owner-gated per decision; see the gate and approval checklist for what is Accepted):**

| Document | Purpose |
| --- | --- |
| [M3-ARCHITECTURE.md](M3-ARCHITECTURE.md) | End-to-end M3 design: schema-driven generation, BYOK, adapters, human approval, draft-only apply, revert, multi-node; explicit non-goals |
| [M4.1-COMPONENT-INTELLIGENCE.md](M4.1-COMPONENT-INTELLIGENCE.md) | M4.1 read-only Component Intelligence catalogue + Component Explorer |
| [M4-ARCHITECTURE.md](M4-ARCHITECTURE.md) | Remaining M4 design: page planning, block compilation, draft apply (not implemented in M4.1) |
| [M3-SEMANTIC-MAPPING.md](M3-SEMANTIC-MAPPING.md) | Persistent site-specific semantic roles, scopes, explicit vs suggested vs guidance, drift detection, storage recommendation |
| [M3-PROVIDERS-BYOK.md](M3-PROVIDERS-BYOK.md) | Provider-independent contract, proposed targets, credential protection, key ring, SSRF/egress, transmission consent |
| [M3-JOBS-PROPOSALS.md](M3-JOBS-PROPOSALS.md) | Job and proposal state machines, persistence, leases, idempotency, retention, audit, the 14-step workflow |
| [M3-UI.md](M3-UI.md) | Lit/UUI UX for Create & Improve, proposal review, settings and history |
| [MARKETING-INTEGRATION.md](MARKETING-INTEGRATION.md) | Optional UMBFY.Marketing boundary; no coupling, no social connectors in readiness |
| [OWNER-DECISIONS.md](OWNER-DECISIONS.md) | Decision record (OD-01 to OD-13) with recommendations, alternatives, consequences and risks |
| [M3-BACKLOG.md](M3-BACKLOG.md) | Implementation-ready descriptions M3.1 to M3.7 and MA-001; none is `Ready` |
| [VALIDATION-EVIDENCE-M2.1.md](VALIDATION-EVIDENCE-M2.1.md) | M2.1 runtime / package verification evidence (PASS/FAIL/BLOCKED/NOT RUN); scoring observations; ADR-0018 still Proposed |
| [ARCHITECTURE-APPROVAL.md](ARCHITECTURE-APPROVAL.md) | Owner checklist for OD-01…OD-13 and ADR-0026 amendments; the M3.2.2 set was Accepted on 2026-12-04 |
| [ADR-0026](../../architecture/adr/0026-content-studio-m3-architecture-amendments.md) | Accepted amendments to ADR-0018 (Shared sequencing, persistence, authz, retention, BYOK, transmission, draft-only) |
| [ADR-0027](../../architecture/adr/0027-content-studio-modular-ai-providers.md) | Independently installable AI provider packages + `AI.Abstractions` family contract (OD-14 distribution Accepted) |
| [M3-AI-PROVIDERS.md](M3-AI-PROVIDERS.md) | Modular provider naming, dependency diagrams, discovery, Settings, routing, packaging QA matrix |
| [M3-2-2-GATE.md](M3-2-2-GATE.md) | M3.2.2 gate: accepted decisions, what M3.2.2A/B implement, what is still blocked |
| [CONSENT-POLICY-v1.md](CONSENT-POLICY-v1.md) | Transmission consent wording, policy `content-studio-transmission-consent-v1` |
| [CONSENT-POLICY-v2.md](CONSENT-POLICY-v2.md) | Superseded by v3 and never released; added the `page-text` category that translation needs (OD-20) |
| [CONSENT-POLICY-v3.md](CONSENT-POLICY-v3.md) | Current wording: `page-text`, and plain words for guidance and names (OD-22) |
| [DATA-PROTECTION-RUNBOOK.md](DATA-PROTECTION-RUNBOOK.md) | Durable Data Protection key ring for IIS, Azure, containers and multi-node hosting |
| [VALIDATION-EVIDENCE-M3.2.2B.md](VALIDATION-EVIDENCE-M3.2.2B.md) | M3.2.2B build/test evidence (SQLite PASS, SQL Server NOT RUN) |
| [VALIDATION-EVIDENCE-M3.3.md](VALIDATION-EVIDENCE-M3.3.md) | M3.3 durable jobs evidence |
| [VALIDATION-EVIDENCE-M3.4.md](VALIDATION-EVIDENCE-M3.4.md) | M3.4 schema-driven generation + proposals evidence |
| [VALIDATION-EVIDENCE-M3.5.md](VALIDATION-EVIDENCE-M3.5.md) | M3.5 AI Studio + proposal review evidence |
| [VALIDATION-EVIDENCE-M3.6.md](VALIDATION-EVIDENCE-M3.6.md) | M3.6 apply/revert evidence |
| [VALIDATION-EVIDENCE-M3.7.md](VALIDATION-EVIDENCE-M3.7.md) | M3.7 integrated validation + release-hardening evidence (formal release NOT READY) |
| [VALIDATION-EVIDENCE-M3.7B.md](VALIDATION-EVIDENCE-M3.7B.md) | M3.7B local runtime validation automation (SQL helpers, orchestrator, Playwright E2E, reconcile) |
| [M3-7-QA-MATRIX.md](M3-7-QA-MATRIX.md) | Consolidated M3.7 QA matrix (PASS/FAIL/BLOCKED/NOT RUN) |
| [M3-7-LOCAL-VALIDATION.md](M3-7-LOCAL-VALIDATION.md) | Owner-run PowerShell/bash for pack, host, Playwright, SQL, multi-node |
| [APPLY-REVERT-RECOVERY-M3.7.md](APPLY-REVERT-RECOVERY-M3.7.md) | BookkeepingIncomplete recovery findings + 0.3.9 fix |
| [OPENAI-OWNER-SMOKE-M3.7.md](OPENAI-OWNER-SMOKE-M3.7.md) | Owner BYOK smoke checklist (no keys in git) |
| [CONTENT-QUALITY-M3.7.md](CONTENT-QUALITY-M3.7.md) | Synthetic quality framework; real OpenAI samples NOT RUN |
| [DEFECT-REGISTER-M3.7.md](DEFECT-REGISTER-M3.7.md) | P0–P3 defect register for M3.7 |
| [RELEASE-READINESS-M3.7.md](RELEASE-READINESS-M3.7.md) | Formal release checklist — NOT READY while OD-02/OD-11 Proposed |
| [RICH-TEXT-SUBSET.md](RICH-TEXT-SUBSET.md) | Implemented rich-text output subset and sanitiser policy (M3.4) |
| [PROMPT-THREAT-MODEL.md](PROMPT-THREAT-MODEL.md) | Implemented prompt/context threat model (M3.4) |

## Non-negotiable product posture

1. **Read/score before generate.** First usable release provides site inventory and explainable content/SEO health without an AI provider.
2. **Propose before write.** Output stays a reviewable proposal; a permitted human explicitly accepts individual changes. Never auto-publish.
3. **Schema first.** Inspect site-specific types/editors and Block Grid configuration. Unknown or unsupported editors are reported and left unchanged.
4. **Bring your own credentials.** Provider adapters operate in the customer's installation with protected settings, usage caps and cost visibility.
5. **Optional integrations.** Starter Kit profiles, Media Order, Content Guard and analytics may enrich the experience, but ContentStudio never references sibling extensions.
6. **No remote work on render paths.** Discovery/scoring are bounded and cached; provider calls and data refreshes run in authorised backoffice/background flows.

## Planning assumptions to confirm with owner

- Package and backoffice product name, first customer persona (agency editor vs site owner), monetisation/feature keys and target v1 deadline.
- Whether the first milestone targets arbitrary Umbraco sites or prioritises the existing `v18.umbfy.com` Starter Kit installation for acceptance testing (code must remain generic).
- Which provider adapters, analytics integrations, supported data type families and deployment environments are in initial commercial scope.
- Exact content score weights, exclusions and thresholds after trialling them on real sites.

No scheduled execution, external content writes or release actions are configured by these documents.
