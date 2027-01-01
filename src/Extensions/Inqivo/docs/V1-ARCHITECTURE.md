# Inqivo V1 — implementation architecture and delivery contract

**Status:** Proposed implementation design (INQ-00); no runtime enforcement, schema or licensing changes in this document. Owner review required. The existing [engineering plan](../README.md) and INQ-01–INQ-09 issues remain the delivery baseline.

## 1. Product and success criteria

UMBFY Inqivo is a native Umbraco forms, submission automation and lead-management package. Install it on a conventional Umbraco site without Starter Kit, Scheduler, Content Studio, a separate workflow product, or a connected UMBFY account. Its differentiator is the journey from a published form through reliable submission processing to an actionable lead, without an external CRM being required.

- NuGet, assembly and root namespace: `UMBFY.Umbraco.Inqivo`; package path: `src/Extensions/Inqivo`.
- Compile against Umbraco 17 APIs, compatible with Umbraco 17 and 18 using the repository's dual-channel build; .NET SDK/central versions inherited from the repository (do not pin conflicting versions).
- Customer site owns form definitions, submissions, contacts, leads, action configuration and execution data. The commercial platform does not receive them by default.
- All V1 milestones must pass; no partial product promotion, no publication until owner release approval.

## 2. Product capability map

| Module | V1 capability | Milestone |
| --- | --- | --- |
| Form Studio | Form list, template, field palette, drag/reorder plus keyboard controls, field properties, preview, settings, draft/publish/archive, published version history | INQ-02/03 |
| Form runtime | Razor renderer independent of Starter Kit, stable field IDs, accessible errors, server-side validation, secure submission API, thank-you result | INQ-04 |
| Submissions | Paginated searchable/filterable inbox, details, form version, status, consent evidence, basic CSV export, privacy operations | INQ-04 |
| Workflows | Form-specific versioned ordered actions, typed settings/mappings, durable background execution, retry history, dead-letter and permissioned retry | INQ-05/06 |
| Contacts & leads | Contact/lead separation, link multiple submissions, deduplication review, status, assignee, notes, timeline and follow-up due view | INQ-07 |
| Analytics | Submissions over time, source/campaign when explicitly captured, lead availability/status and follow-up counts, workflow outcomes; no false conversion rates | INQ-08 |
| Settings | Form defaults, security/retention settings, permissions, diagnostic visibility; no secrets returned by APIs | INQ-01/04/09 |

### Proposed commercial split (owner confirmation before enforcement)

- **Free:** visual form builder, standard fields, single-step form, basic submission inbox, notification email, basic export.
- **Pro:** conditional logic, multi-step forms, lead management, workflow automation beyond basic notification, campaign analytics and advanced integrations. Design the versioned engine to support these without a second submission pipeline.
- **Later / excluded from V1:** hosted form service/SaaS, AI-generated forms, uploads and storage, CRM-specific providers, surveys/quizzes, payments, booking and advanced sales automation. Future UMBFY Connect providers should plug into a stable approved contract; no Connect dependency in V1.
- Subscription expiry must not delete forms, submissions or leads. Exact feature catalogue, gating behavior for already-published forms, and downgrade policy require explicit owner approval before implementation. Free operation cannot depend on portal availability.

**Owner direction (1 January 2027, INQ-09D):** Support Free and Pro with both subscriptions and one-time perpetual licences; all features work on recognized local development hosts. Preserve stored data on expiry, hide ordinary paid records/details, pause paid automation and retain Free operation and authorized privacy erasure. See [licensing and commercial readiness](LICENSING.md) for the capability catalogue, initial Analytics gate, and remaining enforcement and commercial acceptance gates. This is not release authorization.

## 3. Package design and dependency boundaries

Follow ADR-0001/0002/0003/0004/0006/0015, and ADR-0005/0009/0010 for approved Hub/licensing design. One Razor Class Library with internal logical modules is sufficient for V1; avoid many independently distributed assemblies until an actual boundary requires it. Physical folder names are proposed; keep domain rules testable and independent of Umbraco HTTP/UI.

```text
src/Extensions/Inqivo/
  UMBFY.Umbraco.Inqivo/
    Domain/               form versions, validation, lead/workflow invariants
    Application/          use cases, orchestration, persistence/action interfaces
    Persistence/          NPoco repositories, migrations and transactions
    Composers/            DI, configuration and background registration
    Security/             scope resolution, policy evaluation, redaction
    Api/Management/       authenticated backoffice DTOs/endpoints
    Api/Public/           bounded published-form read/submit operations
    Forms/Rendering/      Razor views, view models, frontend assets
    Workflows/Actions/    built-in action providers, execution/lease implementation
    Client/               Lit + TypeScript + UUI, Vite
    wwwroot/App_Plugins/UMBFY.Inqivo/    generated assets
  tests/
    UMBFY.Umbraco.Inqivo.Tests/
    UMBFY.Umbraco.Inqivo.Umbraco17.Tests/
    UMBFY.Umbraco.Inqivo.HostTests/   actual package migrations on SQLite/SQL Server
  docs/
  README.md
  CHANGELOG.md
  umbraco-marketplace.json
```

The validation host may reference the extension; the extension must not reference the host, Core, another extension's implementation, or commercial platform. Shared must remain unchanged unless a genuine multi-package need is approved. Use host DB/Umbraco facilities; no mandatory queue server, Redis, CRM, SMTP or external service. Background work remains functional across multiple nodes, driven by durable DB state.

**Decision INQ-OD-01 (accepted for foundation, 2026-12-29):** Proceed with the recommended ADR-0005-aligned design following the owner's go-ahead to begin development. Include Hub as the standard NuGet dependency; Inqivo code uses Shared contracts only and no Hub implementation types. Register Inqivo navigation in the existing UMBFY backoffice shell, preserving the package section permission and validating access server-side. Use existing package discovery, configuration and diagnostics conventions. Free capabilities work disconnected from the portal and without Starter Kit, Scheduler, Connect or other products. This resolves the original no-Hub assumption; no ADR exception is needed. This is not approval of specific paid feature keys, downgrade behavior, a new permission matrix, or a persistent schema; those remain separate gates.

### Runtime graph

```mermaid
flowchart TD
    Editor[Umbraco backoffice] --> M[Permissioned management API]
    M --> F[Forms and publication]
    M --> I[Submission and lead management]
    M --> W[Workflow definitions and diagnostics]
    Site[Visitor / Razor renderer] --> P[Published form API]
    P --> V[Scope resolution and server validation]
    V --> T[Single acceptance transaction]
    T --> D[(Host Umbraco database)]
    F --> D
    I --> D
    W --> D
    D --> B[Durable outbox worker]
    B --> A[Versioned action providers]
    A --> E[Email / approved webhook]
    A --> I
    B --> D
```

## 4. Editor experience

Use native backoffice extension manifests, Umbraco/UUI controls and package-specific localization; no separate SPA or iframe. Suggested navigation (within approved shell): Overview, Forms, Submissions, Leads, Analytics, Settings. Workflows live within the form workspace, with global execution diagnostics accessible from Overview/Settings. Section visibility is a usability aid, never authorization.

- Forms list: name, site, state, modified date, published version, submission count, search and status filters. Explicit create, edit, duplicate, archive; no implicit publish on save.
- Form workspace: Builder, Settings, Workflows, Submissions, Versions. Builder shows field palette, ordered canvas, properties panel, keyboard reorder, live draft preview and clear save/publish action. Warn on unsaved changes. Validate immediately without making the client authoritative.
- Submissions/Leads: accessible list, filters, paging, details in a workspace or sidebar, visible permitted actions; avoid giant dashboards hiding the inbox. Export/erase require separate permissions and confirmation.
- Overview: truthful counts with date range, clearly distinguish pending workflow attempts, failed actions and accepted submissions; no fabricated views or conversion percentages.
- Empty/loading/error/permission-denied state, responsive layouts, native UI tokens, tab/focus/keyboard/contrast and screen-reader checks. Add Playwright screenshots and real-host journeys to feature PRs as interfaces land.

## 5. Logical persistence (not an approved migration)

Proposed aggregates and relationships; choose final table names, columns, unique constraints, indexes, length limits and migration steps in reviewed milestone PRs. Use stable GUID identities; explicit server clock times in UTC. Unique/foreign constraints and indexes must match query and isolation rules.

| Aggregate | Logical responsibility / constraints |
| --- | --- |
| Form | Stable identity, trusted site scope, draft concurrency token, archive/published pointer |
| FormVersion | Immutable schema and published version number; field IDs survive rename/reorder; unique form/version; no destructive rename |
| Submission | Trusted scope/form/version reference; normalized values keyed by field IDs, acceptance/status, idempotency key scoped to form; retain historic display semantics |
| Consent | Immutable evidence captured against the published consent text/version; retention/erasure handled by a deliberate privacy operation |
| WorkflowDefinition / version | Form-scoped immutable published action snapshot and mappings; validate type/config before publishing |
| Execution, StepExecution, Outbox | Submission/action identity, exact snapshot, state, attempt, available time, lease token/expiry, safe diagnostic reason; unique dedupe keys |
| Contact | Scoped identity, normalized match keys, explicit merge policy, no global cross-site matching |
| Lead, LeadSubmission, LeadActivity | Ownership/status/follow-up, submission association, permitted notes, append-only activity; distinguish operational timeline from security audit |
| Audit/settings | Actor from authenticated principal, operation metadata and retention configuration; redact values/secrets |

Do not relabel submissions when fields change, store submissions as Umbraco content, or store unbounded request bodies. Draft edits use optimistic concurrency; publish validates the complete definition and creates immutable version(s) transactionally. Archive prevents new use without destroying history. Migration approach is additive, idempotent and safe on SQL Server and SQLite, using Umbraco-supported migration coordination; prove retry, fresh install and upgrade. No production PII in tests.

**Decision INQ-OD-02 (initial Forms schema approved, 2026-12-29; remaining decisions open):** The owner approved the bounded schema and migration in [Forms persistence](FORMS-PERSISTENCE.md). The owner subsequently approved the Forms-specific root access and archive rules (INQ-02, 2026-12-29): see [Forms domain engine](FORMS-DOMAIN.md). The owner approved the bounded submission/consent persistence and internal acceptance design (INQ-04A, 2026-12-30): see [submission persistence](SUBMISSIONS-PERSISTENCE.md). INQ-04C.1 read-only submissions inbox access is approved: explicit configured group GUID allowlist plus native section and whole-root Browse scope, no implicit grants (see [inbox contract](SUBMISSIONS-INBOX.md)). INQ-04C.2 export is approved with an independent configured permission, in addition to read access and native scope (see [export contract](SUBMISSIONS-EXPORT.md)). INQ-04C.3 individual submission erasure is approved with an independent explicit deletion grant, transactional consent/value erasure, metadata-only history and internal replay protection (see [manual erasure contract](SUBMISSIONS-ERASURE.md)). INQ-05A workflow persistence is approved: see [workflow persistence](WORKFLOW-PERSISTENCE.md) for the additive version/execution/outbox/step schema and erasure integration. INQ-05B adds the internal validated configuration and same-transaction enqueue foundation; INQ-05C adds the internal durable execution state machine and metadata-only pump; INQ-06A adds the approved [workflow designer and independent grants](WORKFLOW-DESIGNER.md). INQ-06B adds the approved [read-only form-scoped execution diagnostics and separate diagnostic view grant](WORKFLOW-DIAGNOSTICS.md). INQ-07A adds the approved inactive [contact, lead, submission association and metadata-only activity persistence](LEAD-PERSISTENCE.md). INQ-07B approves the [site-scoped lead/contact management contract](LEAD-MANAGEMENT.md) with separate view/manage/delete grants and confirmed manual privacy operations preserving submissions. No hosted worker, provider delivery or operator retry is approved. Automated retention, restore, permission matrices for other modules, subsequent schemas and public API contracts remain gated.

## 6. API and acceptance

Separate authenticated management from anonymous published-form submission; DTOs rather than returning persistence records. INQ-03A's authenticated editor-only routes and payloads are approved under INQ-OD-04 (see [Forms management](FORMS-MANAGEMENT.md)). INQ-04B's independent Razor renderer/native same-page submission contract is approved under INQ-OD-04 (see [public forms](PUBLIC-FORMS.md)); no standalone public API, SDK or provider contract is approved.

**Owner decision — Administrator access (1 January 2027):** The owner requested full Inqivo access for native Umbraco administrators after discovering workflow creation and editing required host allowlists. This supersedes only the prior no-implicit-administrator-operation-grant terms of INQ-04C.1–3, INQ-06A/B and INQ-07B/C. The native Administrators group inherits every currently implemented Inqivo operation grant, including submission read/export/erase, workflow view/manage/diagnostics, and lead view/manage/delete/assignment eligibility. Other groups retain the independent, fail-closed configured grants. All users still require native Inqivo section access, approved/unlocked authenticated identity, authorized live top-level content-root scope and native Browse authorization; existing validation, confirmation, publication, workflow opt-in and erasure safeguards are unchanged. This is not a new section or start-node grant, licensing change, delivery enablement, or database migration.

- Management operations: list/read/edit drafts; validate/publish/archive/version history; inbox list/detail/export/privacy; workflow edit/history/retry; leads/contacts/assignment/activity and settings. All enforce identity, operation permission and resource site scope server-side. Deny by default; never trust a client user ID, site root ID or hidden form value for authorization.
- Public operations: render/read only the allowed published form definition for resolved site/culture; accept typed values only for that published version with bounded field counts, input lengths and request body. Do not expose internal workflow configuration, credentials or submission data. Closed/unpublished/foreign forms must fail safely.
- Define explicit handling for inactive/changed versions and retry before exposing the public contract; reject invalid/stale values predictably. Configurable abuse protections, origin/CSRF strategy appropriate to cookie vs anonymous mode, rate/size controls, honeypot, and idempotency. Use trusted site configuration/resolution and conservative request limits, not user-supplied site identity.
- Acceptance transaction: validate schema and user input; check idempotency; write submission, consent and durable workflow work together; commit before success. Return safe structured validation errors or acceptance reference. A retry of the same accepted request must not create another submission or workflow.
- Render and accept using local data only; SMTP, webhooks and offline licence connectivity are not prerequisites for an accepted submission. Escaping, server validation and non-sensitive telemetry required.
- CSV export is scoped, bounded and formula-injection safe. Explicit retention/export/erasure flows account for contact/lead relationships, queued work and audit trails; do not leak erasure target data in audit or diagnostics.

## 7. Durable workflows and action contract

INQ-05A implements the approved [persistence foundation](WORKFLOW-PERSISTENCE.md); INQ-05B adds validated immutable configuration and transactional enqueue. INQ-05C implements internal form-fenced claims, checkpoint/retry/restart recovery and dead-letter; the production scheduler and actual provider delivery sequence below remain the target, not implemented delivery.

The Inqivo workflow is **submission automation**, not the separately planned UMBFY content approval Workflow package. V1 supports an ordered sequence of registered action providers; no general-purpose scripting or arbitrary executable user input.

1. Publish validated action configuration with the form/workflow version; stable action IDs and typed field mappings.
2. Persist accepted submission and outbox entry atomically; resolve the immutable action snapshot regardless of future edits.
3. Workers claim due work via DB lease/compare-and-set; expire/recover crashed leases. Use bounded retries with backoff, terminal failure and explicit dead-letter state.
4. Persist per-step execution before moving forward; use lease/fencing checks to prevent stale owners updating state. Reattempts keep stable execution/action identity. At-least-once delivery, never promise exactly-once for external providers.
5. Idempotent internal actions and documented external dedupe keys; avoid re-executing completed steps during operator retry. Redact payloads and provider secrets from visible errors. Limit time, concurrency and attempts.
6. V1 built-ins: notification and confirmation emails via configured host/provider; create/update contact, create/assign lead, update submission state; approved HTTP webhook. A provider failure is an execution outcome, not a lost submission.
7. Webhook endpoint validation including allow-list, private network/loopback blocking and redirect/DNS-rebinding protection, bounded body/time, protected secrets and no hidden field control. No unrestricted outbound URL. No third-party calls in rendering or acceptance.
8. Extension provider abstractions are owned by Inqivo; keep them internal until a reviewed public contract is justified for future UMBFY Connect. Starter Kit integration is optional through an approved shared contract or consumer-side renderer configuration; no direct extension-to-extension reference.

Test failure after external send but before local checkpoint, duplicate delivery, lease expiry, worker restart, two simultaneous workers, action configuration change, deletion/erasure interaction and operator retry. The UI distinguishes pending, running, succeeded, retryable and terminal outcomes.

## 8. Lead management and analytics

Contact = person/entity identity within a trusted scope. Lead = business opportunity/inquiry with ownership, status, follow-up and timeline. A lead may link multiple submissions; a submission can remain unlinked. Do not overwrite a human's ownership/status without an explicit configured action. INQ-07A approves the stable statuses New, Contacted, Qualified, Won, Lost; follow-up remains a separately gated timestamp/task indicator. One submission can link to at most one lead; contacts are independent and optional. Automatic matching and merging are disabled. See [lead persistence](LEAD-PERSISTENCE.md).

Aggregate by site/form and selected time range; count accepted submissions, statuses and workflow results from stored facts, and leads by status/follow-up. Campaign values are optional and validated; raw PII is not needed in summary metrics. No conversion denominator without an approved consent-aware view measurement design. Scope permission applied before aggregation.

## 9. Implementation sequence and pull request gates

Existing issues, not new duplicate tickets. Each task is a small reviewable branch from `feature/inqivo`; PRs target only `feature/inqivo` until owner approves V1 promotion. Use sibling names, not `feature/inqivo/...`. Sync reviewed develop changes periodically.

| Gate | Existing issue | Scope and acceptance |
| --- | --- | --- |
| INQ-00 | Architecture review | Hub/distribution direction accepted; synchronization and architecture PRs merged before runtime implementation |
| INQ-01 | #303 P0 | Scaffold RCL/Client/test projects and registration using latest package conventions, section/navigation, diagnostics and management auth proof; lock files, CI scope, clean install U17/U18 SQLite/SQL Server, repeat migrations after schema approval |
| INQ-02 | #304 P0 | Form/field definitions, stable IDs, validation, templates, draft/publish/archive and immutable versions; optimistic concurrency and migration evidence |
| INQ-03 | #305 P1 | Native accessible form editor and preview, version UX; client tests, browser screenshot and publish journey |
| INQ-04 | #306 P0 | Secure independent renderer + public submission, transactional persistence/consent/idempotency; inbox/export/privacy and abuse/scope regression coverage |
| INQ-05 | #307 P0 | Durable action provider pipeline, versioned configuration, outbox/lease/retry/dead-letter; multi-worker and restart tests |
| INQ-06A | #308 P1 | Form-specific workflow designer, independent view/manage permissions, typed field mappings and immutable publication; frontend/management security tests | 
| INQ-06B | #308 P1 | Metadata-only execution history and checkpoint sidebar, independent diagnostics view permission, scoped GET and bounded filters; operator retry, automatic scheduling and delivery remain separately gated |
| INQ-07A | #309 P1 | Inactive scoped contact, lead, submission association and metadata-only activity persistence, stable statuses and transactional erasure integration |
| INQ-07B | #309 P1 | Native Leads/Contacts management API/UI, independent view/manage/delete permissions, confirmed individual deletion, status, activity and scoped association management |
| INQ-07C | #309 P1 | Gated assignment, follow-up, notes and further lead privacy operations |
| INQ-08 | #310 P1 | INQ-08A approved native standalone Form Picker (see [contract](FORM-PICKER.md)); remaining built-ins, optional integration boundary, honest analytics; free/Pro enforcement only after owner approval, diagnostics and end-to-end demo |
| INQ-09 | #311 P0 | Security, accessibility, upgrade and multi-node matrix, docs and packaging, final V1 acceptance |

Dependencies: 01 -> 02 -> 03/04; 04 -> 05; 05 -> 06/07; 06+07 -> 08 -> 09. Start with a focused INQ-01 foundation PR before engines and UI features. Split migration/permission/contract implementation into explicitly approved PRs as appropriate. P1 means feature implementation priority, not optional release omissions.

## 10. Verification and release

- Start from synced branch and audit actual current scaffold, package bootstrap, root npm workspace/lock, solution/host registration, central package ranges and architecture tests. No generated asset/lock changes unrelated to the task.
- Check impact-based CI recognizes Inqivo paths and schedules package build/testing; add focused scope regression and dedicated clean-host/packaged-host coverage if needed rather than running unrelated packages on every Inqivo PR.
- Run `scripts/verify.sh` against the integration base, package unit/architecture/integration tests on both channels, client lint/check/tests/build. Use repository scripts for packing and package validation. Verify nupkg contents and dependencies restore on a clean host (no local project refs or Node requirement).
- CI matrix: U17 & U18 freshly installed and upgrade on SQLite & SQL Server; clean packaged host, permission/anonymous endpoint checks, integration failure and retry, concurrent multi-node lease tests, browser journeys for builder/publish/visitor submit/inbox/lead/workflow; accessible keyboard navigation and screenshots. Record exact executed commands, pass/fail/skips and issues.
- Prove no mandatory Starter Kit/Scheduler/other product dependency or connected account; validate free + licensed behavior on production-class hosts if commercial split approved. No data deletion when entitlement is lost.
- Finalize consumer README, changelog, marketplace metadata, integration examples, operational recovery, retention and uninstall instructions. No brand asset changes here (logo work deferred). Validate package release conventions and dependency publication order.
- Release gate: owner reviews passing INQ-01 through INQ-09 and complete evidence, then PR `feature/inqivo` -> `develop`, integrated ecosystem validation, owner promotion `develop` -> `main`, package-scoped tag/release only under existing policy. No automated merge or release.

## 11. Owner decisions and implementation gates

| Decision | Required before |
| --- | --- |
| INQ-OD-01 — Hub NuGet/navigation integration via Shared (accepted 2026-12-29) | Record in foundation PR; no further ADR exception needed |
| INQ-OD-02 — initial Forms schema/migration and Forms-specific root access/archive approved; INQ-04A submission/consent schema and internal acceptance approved; INQ-04C.3 manual erasure and deletion-specific permission/audit schema approved; INQ-05A inactive workflow persistence and dependent erasure approved; INQ-06A independent workflow view and management permissions approved; INQ-06B independent diagnostics view grant approved; INQ-07A inactive contact/lead persistence and transactional association cleanup approved; INQ-07B independent lead view/manage/delete grants and individual privacy operations approved; other tables, permissions and automated retention policy remain open | Additional persistent schema or permission changes |
| INQ-OD-03 — free/Pro capability keys and downgrade behavior; exact terms | Licence / commercial catalogue changes |
| INQ-OD-04 — scoped backoffice Forms management contract approved 2026-12-29; public visitor API/provider contracts, optional Starter Kit integration and webhook egress policy remain open | Contract or secret-handling changes |

Planning reviews may refine these items. This proposal does not authorize changing an existing ADR, schema, permission policy, commercial entitlement, secrets handling or public contract. Maintain a decision record on the relevant issue and PR before implementation.


### Form-centric backoffice refinement (owner direction, 30 December 2026)

All authorized created forms are browsable beneath Forms, with pagination and site selection. Opening a form uses a durable scoped address and two primary tabs: Form fields and Records. Preview and immutable version history are tools inside Form fields. Records has no cross-form/site picker; its list/export/detail/erase use the existing server authorization and selected form. Native modal confirmation applies to publication, archive, removal of a draft field, unsaved in-app navigation, export and erasure; the browser-controlled unload warning remains necessary for hard reload/close. No new data model, grant, retention, or public endpoint. Future assignment/status/review and visual permissions configuration remain separately gated.
