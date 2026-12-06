# Progressive ContentStudio delivery plan

**Principle:** ship one safe, useful editor-facing vertical slice at a time. Each milestone has a real Umbraco 17 and 18 acceptance test and a reviewable draft PR. No milestone is “done” just because a generator returned text. Owner decides ADR acceptance, licensing and releases.

```mermaid
flowchart TD
  M0["M0: approve architecture and scaffold"] --> M1["M1: discover site schema"]
  M1 --> M2["M2: page audit and SEO scores"]
  M2 --> M3["M3: reviewed text proposals"]
  M3 --> M4["M4: Block Grid proposals"]
  M4 --> M5["M5: media and images"]
  M2 --> M6["M6: optional search insights"]
  M5 --> M7["M7: controlled batch automation"]
  M6 --> M7
```

These are dependency stages, not scheduled release dates; M6 can proceed in parallel once the reporting foundation is stable.

| Milestone | User-visible outcome | Scope and exit criteria | Deliberately deferred |
| --- | --- | --- | --- |
| **M0 — Design gate** | Agreed product boundary and package scaffold | Owner approves ADR-0018/architecture, initial audience and capabilities; run `new-package`; package loads in native Umbraco 17/18 host with proper Hub registration and empty UI; QA skeleton and package tests | Generation, production credentials |
| **M1 — Site intelligence** | Explain what the site contains | Permission-scoped content inventory and culture/site picker; schema/editor/Block Grid capability profiles; unknown editors are skipped with reason; scoped invalidation and pagination; dual-channel tests | Scores, provider access |
| **M2 — Health + SEO MVP** | Every assessable page has explainable findings | Deterministic versioned rules, all-pages and page-workspace views, score coverage/unknown states, issue drilldown, manual remediation checklist, zero AI keys needed; pilot on existing Starter Kit site and custom content-type fixture | Draft generation, analytics, auto fixes |
| **M3 — Text proposals** | Editor can draft and accept individual fields | Provider adapter and encrypted BYOK settings, bounded job queue, strict schema output and whole-result validation, before/after diff, cost estimate, explicit draft save, stale-version refusal, reversible audit; no auto publish | Block Grid creation, image generation |
| **M4 — Block Grid composer** | Safe new/edited block layouts | Allowed-block/area introspection, schema-driven layout selection and explanation, nested content/settings validation, stable unchanged block identities, reject unknown editors, visual review, both-channel editor round-trip tests | Unsupported proprietary editors |
| **M4.1 — Component Intelligence** *(in progress on `feature/ai-content-automation`)* | Read-only Component Explorer + kit-agnostic catalogue | Purpose/readiness classification, placement constraints, fingerprints/cache, dual-channel tests, no AI/writes; foundation for M4.2+ page planning | Page planning, block compilation, draft apply |
| **M5 — Media workflow** | Safe image/alt-text improvements | Existing-media reuse and human-reviewed alt text first; optional generation/upload only after provenance, consent, licence, file validation, limits and review UX are tested | Stock library marketplace integration |
| **M6 — Measured insights** | Connect search performance to pages | Opt-in connector, customer-owned credentials, aggregate landing page/search data, privacy/consent and retention controls, backfill/rate limits, graceful connector outages; show readiness vs observed performance separately | Identity tracking or guaranteed rankings |
| **M7 — Assisted operations** | Bounded multi-page campaigns | Preview scope and budget, queue per-page draft proposals, scheduling with leases/idempotency, approvals and audit, export/reporting and package capability gates; owner-controlled release evidence | Unattended production publishing |
| **M8 — Translation & Localization Studio** *(planned)* | Multilingual editorial workflows | Property/page translation, Block Grid translation, translation memory, glossary, bulk translation, change detection, approval workflows, multilingual SEO; builds on Studio culture fail-closed scoping | Automatic publish of translations; implementing translation inside earlier M3.10.x milestones |

M3.10.x Studio UX milestones (Unified Studio, Dashboard consolidation, Guided onboarding, AI connection redesign, dedicated AI/Proposals/Activity destinations) sit inside M3 delivery on `feature/ai-content-automation` and do not implement M8.

## Definition of ready (a task agents may pick up)

- Issue has `Status: Ready`, one milestone, acceptance examples, relevant file/ADR links and dependency IDs resolved.
- No open design decision that would change persisted schema, trust model, permissions or public contracts.
- Expected Umbraco 17/18 test coverage and a local verification command are specified.
- The authorised branch and ownership constraints are understood. **ContentStudio/AI Content Automation exception (owner decision 2026-11-30):** task branches must target `feature/ai-content-automation`; only an owner-approved, release-ready integration PR may target `develop`. No automatic merge, tag, publication or deployment.

## Definition of done (every implementation PR)

- Code follows ADR-0002/0003/0015/0018 and the package skill; feature gated and opt-in where applicable.
- Positive, negative and adversarial tests cover the changed capability; architecture and both Umbraco channels pass in the agreed environment.
- UI covers permissions, empty/error/loading/stale, accessibility and small-screen behaviour if touched.
- Existing authored content remains unchanged until explicit approval; proposals are applied to drafts only.
- `scripts/verify.sh` or the appropriate documented equivalent is run and actual output summarized; known CI billing block is disclosed, not papered over.
- Docs, changelog and relevant instructions are updated when runtime behaviour changes.
- Draft PR includes Summary / Package impact / Validation / Dependency boundaries, self-review against `REVIEW.md`, owner review requested; **no merge or release action**.

## Incremental PR strategy

Plan small vertical slices (one concern per PR, regression tests included): M0-01 scaffold; M1-01 schema reader; M1-02 permission-filtered inventory; M2-01 score rules; M2-02 list/workspace UI; M3-01 proposal persistence; M3-02 BYOK adapter; M3-03 review/apply; **M4.1 Component Intelligence catalogue + explorer**; M4.2 page planning; M4.3 block compilation; and so on. Avoid building a broad “agent platform” before shipping a reliable audited page scan.

### OpenAI end-to-end content automation (owner direction 2026-12-04)

Prioritize completing the OpenAI workflow before other AI providers. Keep the generation engine provider-independent;
OpenAI is the first reference implementation, not a hardcoded Content Studio dependency. Gemini / Ollama / Anthropic /
Azure OpenAI / DeepSeek remain deferred until this path is validated.

| PR | Title | Gate |
| --- | --- | --- |
| **A** | `test(content-studio): validate OpenAI provider and real content fixtures` | Shipped / merged (#395); OD-03 + connection stack Accepted |
| **B** | `feat(content-studio): implement durable AI generation jobs (M3.3)` | **Authorised** — OD-06, OD-07, OD-08, OD-13 Accepted 2026-12-04 (after architecture approval PR merges) |
| **C** | `feat(content-studio): implement schema-driven AI content generation (M3.4)` | After B; OD-08/09/10 Accepted 2026-12-04; OpenAI-first |
| **D** | `feat(content-studio): introduce AI Studio generation workspace` | After C; OD-08 UI permissions Accepted |

Proposal review, draft application and revert remain M3.5 / M3.6. Each dependent branch starts from the latest
`feature/ai-content-automation`. Draft PRs only; no automatic merge/publish/deploy.

## Dependencies and release gates

- **Shared interface:** only when a consuming package is introduced; additive in 1.x, obey Shared → Hub → dependent package release order. No speculative contract in M0.
- **Infrastructure:** durable Data Protection key ring, idempotent migrations on SQLite/SQL Server, multi-node worker coordination and bounded storage retention are production gates when those features land.
- **Privacy/legal:** data-sharing consent, analytics retention/consent and media usage rights are product gates, not assumptions the code can make.
- **Licensing:** owner chooses free core (recommended: inventory and baseline audits) vs paid capabilities before shipping feature keys. Keep free core useful offline.
- **Environment:** use isolated disposable Umbraco test hosts; never exercise content mutation against `v18.umbfy.com` or customer production without explicit authorisation and backup.

## What “automatic development” means here

The repository skills and issue template make **agent-assisted implementation repeatable**, not unsupervised. A future orchestrator may select one `Ready` issue, plan, change code on a task branch, test, self-review and open a **draft** PR. It must pause for owner approval on design changes, permissions, production secrets, merges and deployments. It must never treat a successful generation run as approval to change a live site. Scheduling/execution infrastructure is a separate, explicitly authorised implementation decision.
