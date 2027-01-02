# UMBFY Inqivo — Engineering Plan (V1)

**Current state (INQ-09F):** native forms, Records, CSV/erasure, scoped workflow automation, CRM, analytics and optional Starter Kit integration are implemented in the preview branch. Free/Pro gating and the shared test-mode billing path are implemented; real Stripe Sandbox, public dependency and deployment acceptance remain outstanding. This is not a publicly installable release. Start with [RC1 preparation and consumer quick-start draft](docs/RC1-PREPARATION.md), [licensing](docs/LICENSING.md), [Sandbox setup](docs/SANDBOX-SETUP.md), and [operations](docs/OPERATIONS.md).

Milestone history: INQ-01 delivered the preview host, Overview/status API and Forms migrations. INQ-02 adds the internal Forms domain and scope-checked application engine. INQ-03A adds the authenticated Forms management API, authorized site selector, list and template-based draft creation. INQ-03B/C add the full-width visual designer, draft save/publish, explicit archive and read-only version history. INQ-04A adds internal normalized submission acceptance and consent persistence; INQ-04B adds the independent published Razor renderer and secure native same-page submission flow. INQ-04C.1 adds a read-only scoped submission inbox, filters and historical detail. INQ-04C.2 adds separately authorized, bounded CSV export. INQ-04C.3 adds independently authorized, individually confirmed transactional submission erasure and metadata-only audit history. The form-centric workspace groups created forms under Forms and offers Form fields and Records tabs, with native confirmation dialogs. INQ-05A adds the approved inactive workflow persistence schema and dependent record erasure. INQ-05B adds validated internal workflow configuration and atomic submission enqueue with immutable versions, an internal metadata-only provider contract and no concrete providers or worker. INQ-05C adds the internal durable site-scoped execution engine, exclusive leases, ordered checkpoints, bounded retry/recovery and dead-letter tracking, coordinated with erasure. INQ-06A adds the form-specific Workflows tab, independent view/manage grants, ordered action configuration and native sidebar mappings with confirmed immutable publication/disable. INQ-06B adds independently authorized, read-only form-specific execution history with status/ID/date filters and an action-checkpoint sidebar. INQ-07A adds the inactive, site-scoped contact/lead/association and metadata-only activity foundation, with transactional association erasure. INQ-07B adds site-scoped contact/lead management with independent view, manage and delete grants, native sidebar editing and manual privacy operations. INQ-07C adds site-scoped assignment, manual follow-up, private notes and deletion history. INQ-08A adds the [native site-scoped Form Picker](docs/FORM-PICKER.md) for Umbraco content editors, with independent Razor placement. INQ-08B adds the [optional Starter Kit Form Block Grid component](docs/STARTER-KIT-INTEGRATION.md), without changing the existing Contact Form. INQ-08C adds an [opt-in bounded host workflow processor](docs/WORKFLOW-PROCESSOR.md), disabled by default with explicit live site allowlisting and no executable providers shipped. INQ-08D adds [explicitly opted-in native SMTP notification and confirmation delivery](docs/WORKFLOW-EMAIL.md), with a durable dispatch reservation, no automatic ambiguous-email retry and transactional erasure coordination. INQ-08E adds [opt-in source-owned automatic contact and lead creation](docs/WORKFLOW-LEADS.md) with atomic checkpoint, dedicated origin provenance, one generated pair per submission, no matching, and transactional source erasure. INQ-08F adds [opt-in signed metadata-only HTTPS webhooks](docs/WORKFLOW-WEBHOOK.md), host-owned site destinations, fenced dispatch reservations and terminal unknown outcomes. INQ-08G adds [site-scoped analytics](docs/ANALYTICS.md), using independent existing view grants and current retained submission, lead and workflow facts over a bounded UTC range. No visitor tracking or conversion rate. INQ-09A hardens public-form validation accessibility and protects the management endpoint inventory with anonymous real-host and attribute regression checks; see the [V1 release gates](docs/RELEASE-READINESS.md). INQ-09B adds two-process shared-database and Data Protection validation for fenced workflow claims, metadata recovery and terminal unknown external-dispatch reservations; see the [multi-node release gate](docs/RELEASE-READINESS.md#inq-09b--multi-node-host-validation). INQ-09C adds published-host restart smoke on Windows and Linux with the [operations runbook](docs/OPERATIONS.md), with actual IIS, production proxy/farm and packaged-NuGet checks still gated. Operator retry and automated retention remain pending. Brand/logo production is deliberately deferred.

See [foundation validation](docs/FOUNDATION-VALIDATION.md) and [Overview validation](docs/OVERVIEW-VALIDATION.md) and [disposable host validation](docs/HOST-VALIDATION.md) for the exact scope and dual-channel checks. The extension remains non-packable pending full V1 validation and approved packaging/licensing decisions. See the [Forms domain and scope decision](docs/FORMS-DOMAIN.md) and [approved Forms management contract](docs/FORMS-MANAGEMENT.md).

Read the proposed [V1 implementation architecture and delivery contract](docs/V1-ARCHITECTURE.md) before starting INQ-01. It records module boundaries, workflow reliability, proposed data/API model, V1 commercial split, milestone acceptance and explicit owner decision gates. INQ-OD-01 confirms the existing ADR-0005 approach: standard Hub NuGet and Shared contracts, no Hub implementation types, and no portal connection required for free features. The [approved public Razor contract](docs/PUBLIC-FORMS.md) records INQ-04B. The [approved inbox read contract](docs/SUBMISSIONS-INBOX.md) records the explicit group and site access requirements. The [approved export contract](docs/SUBMISSIONS-EXPORT.md) records INQ-04C.2. The [approved manual erasure contract](docs/SUBMISSIONS-ERASURE.md) records INQ-04C.3. The [approved workflow persistence foundation](docs/WORKFLOW-PERSISTENCE.md) records INQ-05A/B/C. The [approved workflow designer contract](docs/WORKFLOW-DESIGNER.md) records INQ-06A. The [approved workflow diagnostics contract](docs/WORKFLOW-DIAGNOSTICS.md) records INQ-06B. The [approved lead persistence contract](docs/LEAD-PERSISTENCE.md) records INQ-07A. The [approved lead management contract](docs/LEAD-MANAGEMENT.md) records INQ-07B. Automated retention, other business action providers and future APIs remain gated; commercial capabilities are now implemented with the acceptance limitations recorded above.

## Administrator access

Umbraco's built-in Administrators group has all existing Inqivo operation permissions by default; no group GUID allowlists are required for its members. Native Inqivo section access and authorized whole-site-root Browse scope are still required. Other groups keep the explicit, independent grants documented below. This does not enable workflow delivery or change privacy confirmations. See the [owner decision in the V1 architecture](docs/V1-ARCHITECTURE.md).

## Product
UMBFY Inqivo is an independent native Umbraco forms, submission workflows, contacts and business lead-management package.
- NuGet identity: `UMBFY.Umbraco.Inqivo`
- Backoffice navigation: Inqivo within the existing UMBFY shell, using the package's section permission
- Supported host channels: Umbraco 17 and 18 (verify via separate clean-host tests)
- Main feature branch: `feature/inqivo` (all Inqivo PRs target this branch until full validation; do not merge individual stages directly into develop)
- Package root: `src/Extensions/Inqivo`
- Standard Hub/Shared dependencies aligned with ADR-0005; optional Starter Kit integration. No mandatory connected portal account, Scheduler, Starter Kit, Connect or other product dependency.

## Modules / boundaries
1. **Forms:** stable form IDs, immutable published versions, field definitions, templates, draft/publish/archive lifecycle, server validation.
2. **Submissions:** anonymous published-form endpoint, CSRF/origin and abuse controls appropriate to rendering mode, secure durable persistence, site scoping, idempotency, inbox and CSV export.
3. **Workflows:** form-scoped versioned definitions, ordered action steps, field mappings, typed provider registration, durable outbox, execution log, idempotent retries and dead-letter handling. Implemented concrete actions: native notification/confirmation email, source-owned create-lead and signed metadata-only HTTPS webhook, with explicit site/host opt-ins. Other action declarations and future providers are not executable merely because they appear in a catalogue.
4. **CRM-lite:** contact versus lead separation, assignment, statuses, notes, activity timeline, follow-up dates, multi-submission association.
5. **Analytics:** submission and lead summaries, follow-up SLA indicators; do not claim conversion rate until consent-aware view tracking is implemented.
6. **Backoffice:** Lit + TypeScript + UUI; Overview, Forms and independently authorized CRM/analytics; each selected form has Form fields (designer, preview, versions and settings), Records and Workflows. Workflow execution is gated by permissions, host/site configuration and the relevant entitlements.
7. **Rendering:** independent Razor renderer; Starter Kit integration in optional adapter.

## Data and security invariants
- Do not store submissions as Umbraco content nodes.
- Published form versions are immutable, submissions reference the exact version used.
- Submission acceptance is transactional and never depends on successful email/webhook delivery.
- No reliance on SMTP availability to return successful submission acceptance.
- Metadata execution uses fenced claims and checkpoints; external dispatch reserves before transport and an ambiguous outcome is terminal rather than automatically repeated.
- Scoped permissions are checked server-side, with site isolation.
- User-supplied hidden fields never determine site identity or privileged workflow settings.
- Privacy: independently permissioned manual erasure, consent records, secret protection, no PII in logs and bounded safe CSV export; automatic retention remains disabled.
- Never copy production lead/submission data into development by default.
- Package upgrades need idempotent migrations; multi-node job leasing and recovery tested.

## Proposed persistence model
`umbfyInqivoForm`, `umbfyInqivoFormVersion`, `umbfyInqivoSubmission`, `umbfyInqivoConsent`, `umbfyInqivoContact`, `umbfyInqivoLead`, `umbfyInqivoLeadSubmission`, `umbfyInqivoLeadActivity`, `umbfyInqivoWorkflowVersion`, `umbfyInqivoWorkflowExecution`, `umbfyInqivoWorkflowStep`, `umbfyInqivoWorkflowOutbox`, `uflAudit`, `uflSettings`.
The initial Forms tables are now named `umbfyInqivoForm` and `umbfyInqivoFormVersion` to match the existing UMBFY convention; the approved submission and consent tables follow the same convention. Other names remain provisional. See [submission persistence and validation](docs/SUBMISSIONS-PERSISTENCE.md). See the [approved first persistence slice](docs/FORMS-PERSISTENCE.md) and [real U17/U18 browser screenshots](docs/evidence/inq-01c/README.md).
Use host Umbraco database with supported providers SQLite and SQL Server for V1.

## Milestones
- INQ-01 Foundation: project, registration, dependencies, migration, permissions and smoke tests.
- INQ-02 Forms domain: immutable versions, validation, templates and publishing.
- INQ-03 Backoffice form designer: scoped Management API and full-width native Forms list (03A), visual editor and design-only preview with draft save/publish (03B), archive confirmation and version-history UI (03C).
- INQ-04A Submission persistence and internal acceptance; INQ-04B independent Razor renderer and secure public submission contract; INQ-04C.1 scoped read-only inbox/detail; INQ-04C.2 bounded CSV export; INQ-04C.3 secure manual erasure and metadata-only history; automated retention remains disabled.
- INQ-05A Immutable workflow version, execution, outbox and step persistence (inactive); remaining INQ-05: validated configurations, transactional enqueue, provider abstraction, durable worker, retry/dead-letter.
- INQ-06 Workflow designer and execution diagnostics.
- INQ-07 Contacts/leads, ownership and follow-up.
- INQ-08 Email, webhook, Starter Kit adapter and analytics.
- INQ-09 Security, accessibility, clean install and release hardening.

## Acceptance gate for INQ-01
- Projects follow the monorepo conventions and pinned U17/U18 dependency channels.
- Both fresh Umbraco 17 and 18 hosts install and boot with standard Hub/Shared dependencies; the Inqivo navigation displays for permitted users without requiring a connected portal account.
- Initial migrations apply on clean SQLite and SQL Server and are safe on repeat.
- Backoffice APIs are authorization-protected; section restricted by role.
- Tests run in available CI, with logs and evidence.
- No production deployment, no secrets, no premature package release.

## Integration risk to resolve
The existing Starter Kit V2 backlog includes an Advanced Form Builder item. Align scope and mark Starter Kit as a consumer/integration of Inqivo instead of developing a conflicting form engine.

## Branch and release discipline
Create small feature PRs against `feature/inqivo`, use labels `package:inqivo` and relevant type/priority labels where they already exist. Require build/test evidence and review. Only merge `feature/inqivo` to `develop` after INQ-09.
