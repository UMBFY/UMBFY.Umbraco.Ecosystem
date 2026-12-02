# ContentStudio: planning hub

**Status:** Architecture and delivery proposal. The M0/M1 package (CS-002/CS-003) exists at
[`src/Extensions/ContentStudio`](../../../src/Extensions/ContentStudio/README.md): Hub registration, schema discovery,
property capability classification, Block Grid/List introspection, permission-scoped inventory and a Content-section
dashboard (Overview / All content / Schema). No scoring, proposals or AI providers yet.

**Product:** `UMBFY.Umbraco.ContentStudio`, an independently installable Umbraco 17/18 backoffice package that helps teams understand, improve, create and review website content. It must work with any site's content types. Starter Kit integration improves guidance but is not required.

**Decision baseline:** [ADR-0018](../../architecture/adr/0018-content-generation-schema-driven-byok.md), [ADR-0002](../../architecture/adr/0002-dependency-boundaries.md), [ADR-0003](../../architecture/adr/0003-umbraco-17-18-dual-channel.md), [ADR-0015](../../architecture/adr/0015-render-path-no-external-calls.md). ADR-0018 is currently marked *Proposed*; owner review of the architectural baseline is a gate before implementation. This plan does not override those ADRs.

| Document | Purpose |
| --- | --- |
| [ARCHITECTURE.md](ARCHITECTURE.md) | Boundaries, data contracts, Block Grid selection, proposal engine, security and integration |
| [BACKOFFICE-UX.md](BACKOFFICE-UX.md) | All-pages, page workspace, scoring and review wireframes |
| [DELIVERY-PLAN.md](DELIVERY-PLAN.md) | Progressive milestones, dependencies, release gates and deferred scope |
| [ISSUE-BACKLOG.md](ISSUE-BACKLOG.md) | Small, agent-ready tasks with acceptance tests and prerequisites |
| [QA-TEST-PLAN.md](QA-TEST-PLAN.md) | Quality matrix, adversarial cases, evidence and release acceptance |
| [ENGINEERING-RUNBOOK.md](ENGINEERING-RUNBOOK.md) | Current CLI onboarding, issue handoff, independent CI and guarded execution |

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
