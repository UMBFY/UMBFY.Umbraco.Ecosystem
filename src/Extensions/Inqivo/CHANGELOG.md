# Changelog

## Unreleased — V1 foundation (0.1.0-alpha.1)

- INQ-09F: prepare RC1 draft metadata and consumer/owner release checklist, with a manual package-only validation mode requiring exact published Shared/Hub artifacts from nuget.org and no local or fallback substitute. The existing default isolated matrix and public pack guard remain unchanged. Real public dependencies, actual Sandbox/host evidence, approved licence/distribution and final release version remain gates.

- INQ-09E.5: add the local isolated Stripe Sandbox setup launcher and operator acceptance guide, using test credentials only; actual provider and connected-host acceptance remains Not run.

- INQ-09E.4: add automated Test-provider commercial lifecycle acceptance for both paid billing models and document the real Sandbox and host evidence still required.

- INQ-09E.3: integrate the Hub-connected Inqivo feature catalogue for subscription and perpetual Pro plans, require explicit paid keys, and reject downloadable offline key issuance while preserving existing packages' key issuance. No live pricing, provider, schema, package version or publication changes.

- INQ-09E.2: extend package-only validation to disposable SQL Server and SQLite on Umbraco 17/18, verifying synthetic populated record preservation through restart, uninstall, reinstall and isolated database recovery, standalone and with Starter Kit. No runtime, schema, entitlement or publishing changes; current CI and real operational/commercial acceptance remain required.

- INQ-09E.1: opt-in disposable alpha package gate and package-only Umbraco 17/18 SQLite host install/restart/uninstall validation, standalone and with Starter Kit. Default non-packable, no publication, licence, entitlement or runtime policy changes; actual packaged-host CI remains required.

- INQ-09D.4: enforce workflow action entitlements in the designer and publish fence; retain and lock inaccessible mixed configurations, keep native email Free, and filter execution history before counting or paging. Reopen after renewal without any data deletion. No schema or payment changes.

- INQ-09D.3: enforce Pro CRM access across ordinary APIs and backoffice; retain stored data on expiry, allow existing deletion-authorized exact privacy lookup and erasure without exposing CRM fields, and restore ordinary access on renewal. No schema or payment changes.

- Keep runnable workflows in due order, isolate slow deliveries across sites and show empty picker results only after a search completes.

- INQ-09D.2: gate paid workflow execution before claiming and again before side effects; pause lead automation/metadata/webhooks without consuming a new attempt, resume ordered work on renewal, keep native emails Free and never repeat ambiguous dispatches. Preserve previous attempts, personal data, site/host opt-ins and existing schema.

- INQ-09D.1: shared-context Free/Pro entitlement evaluation, trusted development-host handling, candidate feature catalogue and server-side Analytics restriction. No distribution or checkout changes.

- INQ-09C: extend published preview browser validation with Linux/Windows restart smoke across Umbraco 17/18. Preserve the disposable SQLite database and protected-form key ring across process recycle, validate prior protected form submissions and idempotent receipts, and document deployment, rollback, diagnostics, privacy and remaining acceptance gates. No runtime package, schema, permissions, provider defaults, licence, retention or release changes.

- INQ-09B: exercise two independent disposable Umbraco test processes against the same SQLite or SQL Server database and shared Data Protection key ring. Verify exclusive claims, cross-process context validation, expired metadata-lease recovery and terminal unknown email/webhook reservations without networking or delivery. No production schema, permissions, provider or configuration defaults change.

- INQ-09A: link server-side validation summaries to actual focusable controls, clarify required multi-choice groups, and associate choice inputs with help/error text. Add full anonymous management-route coverage and an assembly-wide authorization/no-store guard; exercise keyboard navigation, encoded option labels, required choices and private invalid/success responses on both channels. No new API, permission, schema, retention, licensing or package release changes.

- INQ-08G: read-only site-scoped analytics with UTC date filter (up to 90 days), daily retained submission counts, current pipeline/overdue follow-up for leads created in the period and current execution outcomes. Enforce independent existing submission, lead and diagnostics view grants; native administrators retain full access within native site scope. No tracking, personal data, conversion metric, schema, licensing or retention changes.

- INQ-08F: add signed, metadata-only webhook delivery for explicitly allowlisted sites; host owns the HTTPS destination and signing key. Validate and pin public IPv4 DNS results, disallow redirects, proxies, URL credentials and field mappings, and reserve each dispatch durably before sending. Non-success or abandoned attempts are terminal unknown; no automatic repeat, response body storage, schema, permission, licensing or retention changes.

- Fix administrator access: native Umbraco Administrators inherit all existing Inqivo operation grants (workflows and diagnostics, records/export/erasure, CRM view/manage/delete and assignment eligibility) without separate configuration. Active authenticated identity, native Inqivo section, live-root Browse scope, validation and destructive confirmation still apply. Non-administrator allowlists remain independent and fail closed. No schema or delivery changes.

- INQ-08E: opt-in source-owned CRM automation for the existing create-lead action. Atomically create one New lead and contact with published name/email/telephone mappings, source association, origin provenance and workflow checkpoint. No contact matching or message copying. Source erasure removes generated CRM data, including edited records and dependent notes; independent CRM records remain unaffected. Prevent cross-submission reuse and replay after manual deletion; additive migration and no new grants.

- INQ-08D: opt-in native SMTP notification and confirmation email actions, host-only per-site recipients, immutable field mappings, fixed text, dispatch reservation outside transport I/O, terminal unknown outcomes and erasure-safe completion. Disabled by default; no webhook, operator retry, retention, schema, licensing or permission changes.

- INQ-08C: opt-in, site-allowlisted background workflow processor using the existing fenced leases. Bounded rotating candidate pages, live-root validation, no attempt for a valid unavailable action, no executable actions shipped and disabled by default. No delivery, operator retry, automatic retention, schema or permission changes.

- INQ-08B: Optional Starter Kit Inqivo Form Block Grid section using the native published-form picker and Razor renderer, shared Intro/Outro and styling, without a sibling dependency. Additive schema, existing Contact Form preserved, fail-closed unavailable placements, cache bypass and dual-channel browser coverage. No delivery or retention.

- INQ-08A: Native single-form content property picker using the plain-string schema, current published name search and validation in native site scope, confirmation for removing a placement, independent Razor rendering. No new database schema, Inqivo management/submission grants, Starter Kit integration, workflow delivery or retention.

- INQ-07C: Site-scoped lead ownership, manual UTC follow-up filters, private notes, extended metadata-only timeline and transactional deletion audit. No automated reminders or external delivery.

- INQ-07B: Add scoped Leads and Contacts management, independent view/manage/delete grants, native detail/create/edit sidebar, name/status search, activity and submission associations with separate submission-read access. Confirmed manual privacy operations preserve original submissions and independently entered contacts. No automated merging, delivery, retention or schema changes.

- INQ-07A: Add inactive site-scoped contact, lead, submission association and metadata-only activity persistence. Stable New, Contacted, Qualified, Won and Lost statuses; transactional revision/activity changes and association cleanup in existing individual submission erasure. No automatic matching/merging, delivery, retention, new permissions or management API.

- INQ-06B: Add secure read-only per-form workflow execution history, bounded filters/pagination, separately granted diagnostics viewing and native checkpoint sidebar. Only metadata and validated action aliases; no submission identities/values, raw configuration, secrets, lease details, mutation, retry or delivery. Erasure continues to remove dependent history.

- INQ-06A: Add the form-specific Workflows tab, scoped management API, separate workflow view and management group grants, native action sidebar, typed mappings, ordered actions and confirmed immutable publication/disable. Actions are configuration only; no external delivery, automated processing, retry, new persistence or changes to record deletion permissions.

- Register Inqivo with Umbraco and the UMBFY shared package registry.
- Expose non-secret foundation diagnostics; keep the registration-only preview visibly incomplete.
- Add idempotency, metadata, diagnostics and dependency-boundary tests for both supported Umbraco channels.

- Add native Inqivo navigation, a read-only Overview and a section-protected Umbraco Management API status endpoint.
- Build the Lit/Vite client through the existing npm workspace and RCL static-asset pipeline.

- Add opt-in validation-host integration and real browser smoke tests for allowed and denied Inqivo section access, anonymous status rejection, Overview navigation and screenshots on both Umbraco channels.

- Add the approved initial Forms persistence schema and package migration; validate actual host migration/replay and database constraints on both channels and both supported providers through CI.
- Preserve the INQ-01C real-host screenshots with source run and checksums.

- Add the internal versioned field model, validation and starter templates, scope-checked draft creation/editing/archiving, transactional publication and paginated version history. No new HTTP contract or grants.
- Add cross-root, stale-revision, concurrent publication, historical snapshot and native access regression tests to both database/provider channels.

- Add the approved authenticated Forms Management API, scoped site selector, native Forms navigation, list and template-based draft creation. Exercise the management lifecycle, permissions, invalid input and version conflicts through the disposable real-host browser journey.

- Add the full-width native Form Studio, field palette and drag/keyboard reorder, field/form settings, read-only design preview, explicit draft saving and immutable publishing. Handle validation, stale revisions, local unsaved changes and archived read-only definitions. Expand Overview and Forms to use the standard available backoffice content area.

- Add explicit saved-revision archive confirmation and read-only, paginated published-version history. Keep unsaved edits isolated from snapshots, handle denied reads and archive conflicts, and polish the single-choice icon and responsive history layout.

- Add the approved additive submission/consent migration and internal acceptance store: validate normalized values against the current immutable publication, serialize with publish/archive, preserve consent evidence, and deduplicate equivalent attempts by form/request key. No public routes or inbox permissions are introduced.

- Add the owner-approved independent Razor renderer and native same-page secure public submission flow, scoped immutable publications, protected expiring context, antiforgery, bounded visitor inputs and local abuse controls. Add real anonymous-browser regression journeys and screenshot capture on both channels. No new permissions or database migration.

- Add the approved deny-by-default group allowlist and native root-scoped submission read API, metadata-only list and historical detail/consent evidence, full-width Submissions UI with filters, pagination and accessible sidebar. No new schema or mutation. Add scoped provider tests and real-browser inbox/denied-state evidence capture.

- Refine the submission inspector to a native Umbraco right sidebar rather than splitting the inbox. Group original metadata, values and consent evidence, keep Close/Refresh/Copy reference in the sidebar footer, preserve full table width, and clear details on close, scope change or access denial.

- Preserve the submission action's focus through the native sidebar closing transition and verify Close and Escape return keyboard focus in the real browser tests.

This is not a published package. Automated retention, workflows and leads remain pending.

- INQ-04C.2: independently authorized, site/form/date-scoped CSV export with confirmation, historical fields and consent evidence, formula neutralization, and bounded all-or-nothing download.

- INQ-04C.3: independent deletion allowlist, native confirmation, atomic submission/consent erasure, scoped metadata-only audit history and one-way replay protection. No automated retention.

- Form-centric navigation: authorized created forms beneath Forms, durable form workspace links, Form fields and Records tabs, form-bound record filters, and native dialog confirmations for publish, archive, draft field removal and unsaved edits. Existing record sidebar, export and erasure permissions remain independent. Legacy Submissions address leads to Forms.


- INQ-05A: additive immutable workflow-version, execution, outbox lease and step checkpoint persistence on SQLite and SQL Server; erase dependent workflow records atomically with the existing confirmed submission deletion. No automatic enqueue, worker, delivery, new permission or retention. Verify fresh install, upgrade/replay, constraints and rollback on both Umbraco channels.

- Add INQ-05B internal strict workflow configuration, append-only publication with optimistic concurrency, and atomic execution/outbox/ordered checkpoint enqueue inside acceptance; no concrete providers, worker, external effects, schema changes or permission changes. Extend actual database host coverage for configuration validation, scope, idempotency, publication, rollback and erasure.

- Add INQ-05C internal durable site-scoped execution state machine with exclusive attempts and expiring leases, ordered checkpoints, bounded backoff, terminal dead-letter and restart recovery; coordinate with submission erasure. No production worker, provider execution, external delivery, permission or schema changes.
