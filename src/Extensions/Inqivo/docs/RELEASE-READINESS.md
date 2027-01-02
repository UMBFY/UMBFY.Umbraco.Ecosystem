# INQ-09 — V1 release readiness

Tracks #311 on `feature/inqivo`. This is an evidence checklist, not release approval. Inqivo remains `0.1.0-alpha.1` / non-packable by default until the owner accepts the release/licensing and distribution contract. Keep PRs focused and review actual workflow artifacts and failures; never infer a pass from a job being queued or from an unrelated workflow.

## INQ-09A — security and accessibility hardening

- Verify every current versioned management route rejects unauthenticated GET/POST/PUT requests before executing. The browser suite covers all 51 current actions (status, forms, submissions, workflow configuration and diagnostics, CRM, picker, analytics). The assembly-wide unit guard discovers new controllers/actions and requires explicit native backoffice authorization, no anonymous override and no-store metadata. The only anonymous controller must expose only the POST action with native encrypted route, antiforgery and request-size attributes. This complements, not replaces, existing active actor/site/access-grant checks and role-isolation browser scenarios.
- Public form validation keeps the existing same-page protected contract; linked safe field errors target actual controls, including grouped choices, and use native HTML without new client script. On the disposable U17/U18 host verify keyboard error-link focus, checked-state via Space, required multi-choice descriptions, encoded editor-supplied option text, and no-store on success and validation responses. Review error/desktop/mobile/success screenshots from the real host.
- No change to stored personal data, scope, operation grants, tracking, retention, delivery opt-in, external dispatch, entitlement, published API contract or dependencies.

## INQ-09B — multi-node host validation

The existing U17/U18 SQLite and SQL Server migration CI matrix runs `WorkflowEngine_MultiProcessClaimsAndAbandonedDispatchesAreFenced`. It boots an independent test process against the parent's disposable database and shared Data Protection key ring, with a separate local content directory. A current-user-only local pipe coordinates synthetic test inputs and claims; neither host sends real email or webhooks.

Required assertions:

- Verify protected public-form context issued by either host can be read by the other for the correct page and fails for changed page/site scope.
- Compete for the same queued step before either node checkpoints; exactly one lease is acquired. Complete the remaining step without duplicate checkpoint attempts.
- On the peer, claim a metadata step and reserve email and webhook dispatches; exit without completing these operations. Reject premature claims while leases are active.
- After expiry, recover only the metadata step with a new fencing token; reject its stale lease and repeated checkpoints. Dead-letter the external reservations as unknown instead of re-dispatching; reject late completion and check that outbox rows are removed.
- Bound peer runtime, clean up only the owning fixture's database and key ring, and never log context or lease tokens. The default host worker remains disabled; providers are test-only catalog entries.

The parent and peer are separate processes using TestServer and the actual persistence engine. This is not proof of a load balancer, real SMTP/HTTPS delivery, a forced OS crash, IIS or a live production farm. The test shuts down a host with deliberately unfinished persisted work and advances a synthetic clock instead of waiting for a real lease timeout. Review all four CI results before accepting this evidence.

### Deployment validation still required

For a disposable production-like Linux and Windows/IIS installation: provision a shared supported database and protected, ACL-restricted, durable Data Protection key ring with the same application identity on all nodes; verify proxy forwarding, no-store/cache bypass and route/antiforgery behavior. Submit synthetic forms alternating between nodes and restart one node while only test workflow actions are enabled. Verify leases, terminal unknown external-dispatch behavior, and erasure against the shared records. Do not configure live recipients, endpoints or signing keys. Record OS/host/channel/provider, observed results and any limitations before promotion.

## INQ-09C — published-host restart and operational readiness

Extend the browser workflow to U17/U18 on Linux and Windows with a fresh published project-reference Kestrel/SQLite fixture. The Linux jobs retain the full browser suite; both platforms run the dedicated restart smoke, sharing the database, private disposable key ring, URL and published app across two successive actual processes. Validate retained publication, pre-restart protected requests, no duplicate receipts, no-store, anonymous denial and static assets. External workflow execution remains explicitly off.

See the [operations runbook](OPERATIONS.md) for preflight, controlled upgrades and rollback, backup/restore and ambiguous-dispatch reconciliation, permission safeguards, diagnostics, manual privacy and uninstall guidance. Review the same-commit browser evidence. Actual IIS, real load balancer, proxy/TLS controls, SQL Server browser and clean packaged NuGet installations remain separate gates; use the runbook's manual acceptance record, not simulated evidence.

## Gates before promotion to develop

| Gate | Required evidence | Current scope / remaining work |
| --- | --- | --- |
| Unit/architecture | Existing CI + foundation, compatibility and client jobs for U17/U18; run `scripts/verify.sh` against integration base | Verify the current PR commit, not just predecessor commits. |
| DB clean/upgrade | Dedicated SQLite and SQL Server jobs for U17/U18, migrations repeat safely, retained records remain correct | Existing project-reference host migration/upgrade suites; review CI for both channels/providers. |
| Security and privacy | Anonymous and role-specific endpoint checks; foreign/child site, safe output, CSV, idempotency, erasure, revocation, bounded inputs, secrets redaction | Existing feature regression coverage plus INQ-09A, no risk acceptance. |
| Accessibility and UX | Keyboard-only form, editor, sidebar, picker and analytics journeys; screen-reader/contrast, 390px and desktop actual screenshots | Public form keyboard and label regression in 09A; broader manual backoffice accessibility review outstanding. |
| Multi-node | Two independent hosts sharing database and Data Protection key ring, simultaneously claim/expire leases, restart and fenced dispatch, no duplicate unsafe sends | 09B adds independent-process TestServer coverage to the U17/U18 and SQLite/SQL Server matrix; inspect actual CI results. Real load-balanced Linux/Windows deployment evidence remains separate. |
| Clean package | Standard published Shared/Hub dependencies, no project references, no Node at consumer install; restore/install/restart, U17/U18, both providers; Razor and static web assets | INQ-09E.1 internal SQLite package gate passed at PR #685. INQ-09E.2 extends the matrix to SQL Server and populated lifecycle/recovery fixtures; review current CI. Published dependency and authenticated browser acceptance remain separate. |
| OS runtime | Linux and supported Windows/IIS deployment, trusted proxy/forwarding and request limits, shared key ring, no-store/cache bypass | 09C adds published Linux/Windows Kestrel restart smoke; actual IIS, proxy/TLS and load-balanced deployment are still outstanding. |
| Operations | Consumer installation/configuration/upgrade, backup/restore, diagnostics, opt-in worker/site/provider safeguards, failure recovery, retention/uninstall instructions | 09C consolidates the operations runbook; INQ-09E.2 adds disposable package DB/key-ring recovery and uninstall/reinstall rehearsal; real production-like recovery and owner retention decision remain outstanding. |
| Commercial | Approved free/Pro capability catalogue, downgrade and offline licensing behavior, dependency publication order, Marketplace and NuGet metadata/legal copy | Owner decision INQ-OD-03 required. No licensing or publishing in this PR. |

## INQ-09D.1 — commercial entitlement foundation and Analytics gate

See [licensing and commercial readiness](LICENSING.md). The owner approved Free/Pro operation with subscription and one-time payment support, unrestricted local development, and preservation/hiding of paid data on expiry. A shared-context entitlement evaluator, candidate portal catalogue and Analytics gate are implemented in this slice. CRM and workflow enforcement, privacy-only access, checkout/fulfillment and production-class entitlement verification are still outstanding. No package publication, payment or external delivery changes.

## INQ-09D.2 — workflow execution entitlement gate

See [licensing](LICENSING.md#inq-09d2--scheduled-execution-contract). The worker checks paid action eligibility before claiming and again before paid side effects; expired/unavailable work stays ordered and queued without consuming a new attempt. An owned, unstarted claim is reversible on entitlement loss, but committed or ambiguous dispatches are not. Host tests cover Free email without licence lookup, CRM/webhook pause and renewal, loss after claim, earlier attempt preservation and terminal abandoned dispatch. No schema, provider defaults or public/API contract changes. Remaining gates: CRM ordinary UI/API restrictions and privacy-only erasure access, workflow designer/diagnostics, renewal UX, platform purchase and packaged-host validation.

## Remaining owner decisions

- Automatic submission/lead retention and operator retry of external delivery: remain disabled; require reviewed privacy and duplicate/unknown-outcome semantics before implementation. Determine whether they are V1 requirements or documented deferred features.
- Commercial entitlement split, distribution/packability and release version: explicit approval required; no alteration here.
- No production content, keys, live email/webhook destinations or real visitor data in validation. Keep worker/provider opt-ins disabled by default until explicitly configured by an authorized host administrator.
- After all mandatory gates are executed and reviewed, only the owner promotes `feature/inqivo` to `develop`, then `main`, and handles release. Do not close #311 or tag/publish merely because an INQ-09 slice merges.


## INQ-09D.3 — CRM entitlement gate and privacy lookup

Ordinary CRM APIs and backoffice browsing require the CRM capability plus existing permissions. Exact-match privacy lookup and erasure remain independently authorized and return only identifiers and concurrency tokens; no expiry-driven data deletion. Verify real-host Free, paid, expired and renewed access and privacy roles before release. Workflow designer/diagnostics enforcement and commerce remain outstanding.

## INQ-09D.4 — workflow designer and diagnostics entitlement gate

The same immutable-version action policy applies to workflow publication, catalogue and diagnostics. Free native emails remain available. Mixed or unavailable configurations are hidden and not editable, including disable/replacement; restricted execution history excludes hidden versions before paging and counting, with a bounded version filter and exact-ID lookup. No expiry-driven data changes. Both provider and channel host tests cover denial, Free email, partial capabilities, retained configurations, historical execution visibility and renewal. Actual CI and production-like Free/paid/expired/renewed browser validation are required before release. Next: platform subscription/perpetual purchase fulfillment and packaged-host validation.

## INQ-09D.7B — commercial platform and package integration checkpoint

Synchronize the reviewed shared platform work from `develop` into `feature/inqivo` before package acceptance. This brings the subscription/perpetual purchase foundations, Test/Stripe Sandbox checkout and full-refund ledger, scoped purchase management, and the [Sandbox acceptance verifier](../../../../docs/ecosystem/STRIPE-SANDBOX-PURCHASE-ACCEPTANCE.md) into the same integration history as the existing Inqivo entitlement gates. The real Sandbox purchase, refund, event replay and host access acceptance has not been recorded here; the verifier alone is not that evidence.

Preserve the optional Inqivo Form integration alongside the latest Starter Kit release candidate and Hub changes. Validate the synchronization commit through the existing U17/U18 foundation, browser, SQLite and SQL Server migration suites, plus the general architecture and Ecosystem CI. Keep the preview host and consumer package dependency graphs separate and check both standalone Inqivo and Inqivo with Starter Kit. Confirm native admin access, Free/Pro/expired/renewed entitlement behavior (including retained records and privacy-only access), and unrelated package behavior without modifying licensing or production settings.

The package remains non-packable at `0.1.0-alpha.1`. No product catalogue entry, price, live purchase activation, package version change, release or distribution decision is made by synchronization. The owner must review real acceptance evidence and approve the clean package/distribution contract before an RC can be prepared. Do not promote the branch to `develop` or close #311 on the strength of this sync alone.

## INQ-09E.1 — internal packaged-host gate

Owner-approved internal validation only. Keep the alpha version and default non-packable status. See [internal package validation](INTERNAL-PACKAGE.md). The disposable feed and fresh package-only hosts check standalone and Starter Kit coexistence, compiled Razor/static assets, migration checkpoint, anonymous API denial, process restart and uninstall with retained schema. No package files or host-sensitive artifacts are uploaded. This is not a public distribution decision or proof of populated-record retention, SQL Server packaged operation, payment acceptance or live licensing. Require both current CI matrix jobs to pass before treating this gate as evidence.

## INQ-09E.2 — SQL Server packaged-host and populated lifecycle evidence

Extend the internal package gate to four Umbraco channel/provider combinations: U17 and U18
on SQLite and SQL Server 2022, each standalone and alongside Starter Kit. Use an isolated
SQL Server container with a generated loopback port, credentials and database names, never
an existing server or DB. Preserve the internal alpha packaging and delivery defaults.

After clean migration and startup, stop the process and seed seven synthetic related
rows into the actual schema (form, immutable version, submission with values, consent,
contact, lead and submission association). Assert exact values, counts and associations
remain after restart, package removal with Hub/Starter Kit retained, and fresh reinstall.
Rehearse copying database and private key ring into independent locations; verify restored
host boot and unchanged original and restored rows. This is a test-only migration
fixture, not authenticated creation, licence enforcement, real customer data or live
IIS/proxy/load-balancer/production backup evidence. Review all four current matrix results;
never infer acceptance from the prior SQLite-only PR. See [internal package validation](INTERNAL-PACKAGE.md).

## INQ-09E.3 — Hub-connected commercial catalogue and offline issuance exclusion

Owner approved connected Free/Pro, subscription and perpetual licences, with downloadable offline keys deferred. Embed the package catalogue, require all four paid keys explicitly before a paid plan is active, preserve Free-only null-list behavior, and separate downloadable key eligibility from catalogue availability. Existing offline-enabled packages keep their issuance behavior. Admin quick setup selects the Pro keys explicitly; the plan editor describes the required selection. Both billing models, Free/active-plan capability validation, catalogue parity and excluded offline keys have regression tests. No live product, plan, price, payment, package publication, migration, or change to the permission/entitlement gates. Review the current CI results; actual Sandbox and operational acceptance still remain.

## INQ-09E.4 — automated commercial acceptance (Test provider)

The focused API acceptance fixture creates a fresh SQLite platform, publishes an Inqivo Pro subscription or perpetual price through Admin, activates an Inqivo Free plan, registers and claims a production-named installation through the real activation API, and exercises checkout, outbox issuance and the actual installation licence HTTP response consumed by the Shared Hub mapper. Both cases keep the same installation and Free licence. Subscription covers a paid test invoice, grace exhaustion using the real dunning service with a synthetic elapsed time, payment recovery, renewed validity, scheduled cancellation and the provider's end-of-period notification. Perpetual covers single grant, no usage expiry, confirmed full refund, refund replay and a late payment event. Check that the recovered subscription retains its paid entitlement, assignment and licence identities and that final expiry/refund exposes only Free. The fixture uses the in-process Test provider with an ephemeral webhook secret, isolated records and no real payments or production configuration.

See [commercial acceptance](COMMERCIAL-ACCEPTANCE.md) for how to run the focused test and record the remaining real Stripe Sandbox and connected-host evidence. Existing Inqivo host tests separately exercise retained CRM/workflow/submission data, Free email and privacy-only deletion across entitlement changes. These are complementary automated checks, not proof of an actual payment, Stripe delivery, network-connected Hub refresh, or operational deployment. Require a green current CI result and the separate manual acceptance evidence before release.

## INQ-09E.5 — local Sandbox setup (operator-run)

See [local Stripe Sandbox setup](SANDBOX-SETUP.md). The offline-tested launcher prepares fresh, loopback-only Staging API, Admin and Portal processes with an isolated SQLite database, ephemeral JWT keys, test-mode Stripe credentials supplied privately at runtime, no copied application settings, no demo seed or SMTP delivery, and bounded readiness checks. The actual Hub-connected host, catalogue creation, provider event/payment journeys and operational evidence remain operator-run. No live activation, publication or deployment. The real Sandbox gate remains Not run until the owner reviews evidence.

## INQ-09F — RC1 preparation and published dependency gate

See [RC1 preparation](RC1-PREPARATION.md) for the inspected package metadata, candidate customer-facing guide and proposed version, dated dependency findings and remaining owner decisions. The existing internal package validator adds an explicit manual published dependency source mode: no local Shared/Hub substitutes, exact nuget.org source mapping and package-cache origin checks, preserving the installed/restarted/uninstalled/reinstalled lifecycle. The four default CI matrix jobs still use the isolated same-commit local feed. Public restore has not run; the observed Hub release is older than the tested candidate minimum. No version, licence, runtime, release, live payment or distribution setting change. Require actual published-source and final approved artifact evidence separately.

## INQ-09F — coordinated Starter Kit release validation

Extend the package-only matrix with the Starter Kit-first installation order on a separate
owned database in addition to simultaneous installation. Verify the native Contact Form
and optional Inqivo Form Block Grid schema; no original catalogue entries disappear,
no duplicates arise, and migrated fixture data survives removal/reinstall. Require both
U17/U18 full Starter Kit QA jobs in the coordinated workflow, as well as all four
package-host jobs and the existing Inqivo/browser/migration/architecture gates. The
[RC1 coordinated release gate](RC1-PREPARATION.md#4-coordinated-starter-kit--hub--inqivo-release-gate)
also requires an actual prior-release Starter Kit content-upgrade rehearsal, exact
published Shared/Hub dependencies and final approved artifact acceptance. The
added gates must run and pass; no CI or production acceptance is implied by their implementation.

### Order to finish V1 (owner acceptance record)

1. **Automated internal release gates:** latest unit/architecture, migration, browser and
   packaged-host matrices green, including lifecycle and recovery. Review actual results.
2. **Commercial catalogue decision:** owner approved Hub-connected Free/Pro, subscription
   and perpetual grants, and exclusion of downloadable offline keys. Verify INQ-09E.3 CI.
   Do not enable live catalogue, pricing or checkout on the strength of tests.
3. **Actual Sandbox lifecycle:** in an isolated platform, complete recurring subscription
   (payment, cancellation/expiry, renewal/reactivation) and one-time purchase (grant,
   assignment, replay, refund/revocation) using test-mode provider events. Follow the shared
   [Sandbox verifier](../../../../docs/ecosystem/STRIPE-SANDBOX-PURCHASE-ACCEPTANCE.md)
   for the perpetual path. Record provider event handling and real installation entitlement
   transitions, including Free features, gated CRM/workflows/analytics, retained records,
   privacy-only erasure and renewal. Use a production-like canonical host so development
   bypass does not invalidate the proof; do not use real customer data or log tokens.
4. **Deployment acceptance:** execute the [operations manual acceptance record](OPERATIONS.md)
   in approved isolated Linux and Windows/IIS environments, including proxy/cache, trusted key
   ring, actual multi-node behavior, supported DB, rollback and native permission checks.
   Review broader accessibility and real paid/free browser journeys.
5. **Release approval:** decide unsupported/deferred automatic retention and operator retry
   explicitly, verify real published Shared/Hub dependency versions, agree distribution terms
   and RC version/metadata, review the evidence and then have the owner promote the integration
   branch through the documented release process.

Nothing in this checklist authorizes package publication, production changes, real payments
or automatic retention. Record each result against a specific commit with pass/fail/not run;
do not close #311 until the mandatory owner-reviewed gates are satisfied.
