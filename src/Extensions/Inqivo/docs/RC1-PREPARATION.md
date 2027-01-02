# INQ-09F — V1 RC1 preparation (draft, release blocked)

**Not a release approval.** The proposed first release candidate is `1.0.0-rc.1`.
The checked-in package, client and manifest remain `0.1.0-alpha.1`, non-packable by
default. The internal validation pack is not a public distribution. Keep the version,
package guard, source licence, product plans, pricing and production payment settings
unchanged until individually reviewed. See [V1 release readiness](RELEASE-READINESS.md).

## 1. Dependency and installation audit

Baseline: integration commit `ac23a11526ebe79e1eeed42b1d5f7405aa133143`,
reviewed 2 January 2027. The PR #691 head passed all five CI workflows; that evidence
does not cover subsequent commits or prove published dependency use.

| Concern | Inspected state | RC1 gate |
| --- | --- | --- |
| Target framework | .NET 10; host pins Umbraco 17.9.0 and 18.4.0 | Both pinned channels on SQLite and SQL Server. Do not claim all older patches support until tested. |
| Inqivo version | Project, client, manifest: 0.1.0-alpha.1 | Align approved RC version in all three, root npm lock and changelog; do not rename package ID or static asset alias. |
| Default packing | IsPackable=false; internal alpha/17 guard | Keep until owner approves public packaging and terms. |
| Shared | Checkout 1.2.0; GitHub release Shared/v1.2.0 exists | Verify exact 1.2.0 on nuget.org and package-only clean host. |
| Hub | Checkout 1.2.0; latest observed GitHub release Hub/v1.1.1, no Hub/v1.2.0 tag observed | Publish/verify compatible Hub through its own reviewed release stream before Inqivo; never lower the floor merely to get a restore. |
| Dependency range | Internal pack uses Shared and Hub both [1.2.0,2.0.0), CMS Core/Infrastructure/Web.Common/Web.Website [17.9.0,19.0.0) | Review actual public range based on clean consumer evidence. Do not claim generic [17.0.0,19.0.0) is validated by pinned-channel tests. |
| Generic packaging | scripts/common.ps1 defaults Shared [1.1.0,2.0.0) and Hub [1.0.0,2.0.0); no Inqivo overrides yet | When public pack is approved, set explicit Inqivo ranges in the relevant pack/rewrite/validation paths and ensure all CMS dependencies, including Web.Website, use the agreed range. Keep Management compile-only/host-provided; inspect final nuspec. |
| Optional Starter Kit | Local candidate works alongside Inqivo in internal matrix, no mandatory dependency | Validate actual compatible Starter Kit distribution and existing native Contact Form independently. |
| Consumer package | Internal pack checks compiled Razor/static assets, no embedded sibling binaries/client source/keys, no Node requirement | Repeat final public RC artifact checks; explicitly review symbol and source distribution, no accidental embedding of proprietary source or test files. |
| Hub registry description | Still identifies a foundation preview and says runtime features unavailable, with Warning status and no advertised capabilities | Review customer-facing description/status/capability flags deliberately for the approved RC; do not alter entitlement policy. |
| Marketplace | No Inqivo listing or product icon committed | Owner-approved artwork, product copy, functional screenshots and listing schema validation before publication. |
| Legal | Inqivo is not included in root commercial licence scope or commercial EULA named package list | Owner and qualified legal review of licence text, ownership, prior grants, connected-entitlement and perpetual-use/support terms. No licence change made here. |

GitHub release records: [Shared v1.2.0](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/releases/tag/Shared/v1.2.0),
[Hub v1.1.1](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/releases/tag/Hub/v1.1.1).
An existing GitHub release is not evidence of NuGet availability; the exact public-feed
versions were not independently retrievable during this audit. Verify using the real
package restore below, not an internally packed copy or a lower dependency floor.

### New manual published-dependency gate

The existing [disposable internal package validator](INTERNAL-PACKAGE.md) now supports
`--dependency-source published`. Run only after exact Shared and Hub 1.2.0 are available
on nuget.org (review contract again if dependencies advance):

```powershell
npm ci
python scripts/validation/InqivoPackagedHost/validate.py --channel 17 --dependency-source published
python scripts/validation/InqivoPackagedHost/validate.py --channel 18 --dependency-source published
python scripts/validation/InqivoPackagedHost/validate.py --channel 17 --database sqlserver --dependency-source published
python scripts/validation/InqivoPackagedHost/validate.py --channel 18 --database sqlserver --dependency-source published
```

This is still an **internal alpha** candidate. Build the candidate and local Starter Kit
from the checkout, but do not pack local Shared or Hub or put them in the disposable
feed. Exact package-source mapping requires Shared and Hub from nuget.org, bypasses
the existing HTTP cache, and requires the fresh consumer cache to be the only package
folder. The restore graph must contain expected exact versions and no project references;
verify the source recorded in each dependency's .nupkg.metadata. This is evidence of
configured official feed use, not package signature or security audit (see Microsoft’s [package-origin troubleshooting guidance](https://learn.microsoft.com/en-us/nuget/concepts/troubleshooting-installed-packages)). Both standalone
and coexistence scenarios exercise the same lifecycle and database recovery tests.
Do not silently fall back to checkout packages if the public restore fails.

Existing CI retains the isolated same-commit local feed matrix and offline regression
coverage; the new public mode is manual so current CI does not depend on unpublished
versions. It does not prove the published Starter Kit artifact, an authenticated
connected-host journey, live payment lifecycle, or final RC artifact. Run the full
public-artifact acceptance again once the RC distribution contract is approved.

## 2. Candidate customer-facing metadata (copy draft)

| Field | Proposed value |
| --- | --- |
| Package ID | UMBFY.Umbraco.Inqivo |
| Title | UMBFY Inqivo for Umbraco |
| Release | 1.0.0-rc.1 (proposed, not stamped) |
| Short description | Native form builder, inquiry records, submission automation and lead management for Umbraco. |
| Tags | umbraco;umbraco-cms;umbfy;umbraco-marketplace;forms;form-builder;workflows;leads;crm;freemium;umbraco-v17;umbraco-v18 |
| Publisher | UMBFY Technologies LLP (existing package authors: krishparmar;UMBFY) |
| Package and author links | https://www.umbfy.com |
| Marketplace package type | Package |
| Marketplace license types | Proposed Free, Subscription, Purchase; do not advertise Purchase as available until the live perpetual path is reviewed and enabled. |
| Marketplace category | Select the appropriate category in the current schema/validator; not verified yet. |

**Listing description — draft**

UMBFY Inqivo brings forms and inquiry management into the native Umbraco backoffice.
Create and publish site-scoped forms, embed them through Razor or the optional Starter
Kit integration, review submission records and export authorized data. The planned Pro
tier adds contacts and lead follow-up, advanced form workflow configuration and
diagnostics, signed metadata-only webhooks and analytics. Keep using the free forms
features without a portal connection. Paid use is planned through Hub-connected
subscriptions and perpetual licences; stored paid records are retained, but ordinary
paid access is restricted if the entitlement is lost.

Use the tested Umbraco 17/18 channels and supported host database providers. Workflow
execution requires explicit host/site configuration; no automated external activity
runs by default. Automatic retention, operator redrive, contact merging, visitor
tracking/conversion reporting and downloadable offline keys are not part of this RC
proposal. No promises about availability dates, production pricing, service levels,
support term, lifetime upgrades or unapproved distribution terms.

The published listing will need:

- Approved original Inqivo product icon, product logo and actual screenshots covering
  form designer, records, workflows, CRM and analytics (using synthetic data).
  Do not use unrelated package branding or misleading preview mockups.
- Owner-approved product documentation and support links following the current UMBFY
  website convention. Verify each actual public URL and Marketplace schema before
  creating the discoverable listing. The current schema could not be independently
  retrieved during this audit.
- Licence types aligned with the approved offering, not a claim that any live payment
  mode is already available. The existing shared commercial terms list other packages
  and refer to licence keys, whereas Inqivo is planned as connected entitlements.
  Legal review must resolve that distinction; this file is not an EULA.
- Reviewed release notes, reader-facing README, dependency floors, licence acceptance
  metadata and package contents. Only in the future approved release PR should the
  recognized Marketplace JSON, final csproj metadata and release version be activated.

## 3. Consumer quick-start draft

This is a guide for review/testing, not an instruction to install an unapproved alpha
from an external feed. Before release use the [internal validation procedure](INTERNAL-PACKAGE.md).
After the approved public package exists, install the approved version in a clean
supported Umbraco site using normal NuGet package management. The standard Shared/Hub
dependencies are supplied through NuGet; do not add project references or Node to
the consumer just to install Inqivo.

1. Back up the website and database; test a clean or upgraded application in staging.
   Start the native Umbraco host and review migration completion and package registry.
2. In the backoffice grant the Inqivo section and whole-site-root scope. Built-in
   Administrators have operation permissions by default, not a bypass for native
   section/root authorization. Other user groups have separate view/manage/delete,
   export, workflow and CRM grants.
3. In Forms, select a live top-level website, create a draft, define fields and
   validation, then publish. Submissions always refer to the immutable publication.
4. Place a published form with [the native Form Picker](FORM-PICKER.md), or use the
   [standalone Razor renderer](PUBLIC-FORMS.md) with a valid server-owned GUID.
   If both packages are installed, the optional [Starter Kit Inqivo Form block](STARTER-KIT-INTEGRATION.md)
   is additive; the original Contact Form remains independent.
5. Submit a synthetic enquiry on the actual published page, check Records, try
   scoped CSV export and independently authorized manual erasure. Public rendering
   and accepting records do not require a connected portal account.
6. Optional Pro use: connect through Hub on a production-like canonical host and
   obtain the valid plan through the approved platform. See [licensing](LICENSING.md):
   no downloadable offline key, recognized development hosts allow unrestricted
   local development, expiry hides paid data and pauses paid workflow claims rather
   than deleting data. Independently authorized privacy-only operations remain
   available. A locally enabled development bypass is not proof of a paid licence.
7. Leave the worker disabled until the host administrator has reviewed the site
   allowlist, migration compatibility, permission and privacy policy, recipients and
   any existing queue. Enable only the intended site and action: [processor](WORKFLOW-PROCESSOR.md),
   [native email](WORKFLOW-EMAIL.md), [lead automation](WORKFLOW-LEADS.md),
   [metadata-only webhook](WORKFLOW-WEBHOOK.md). Do not use real data or recipients
   for acceptance. Failed/ambiguous external deliveries require reviewed
   reconciliation, not manual replay.
8. Use the [operations runbook](OPERATIONS.md) for upgrade, shared Data Protection,
   reverse proxy and cache, rollout, backup/restore, rollback and uninstall. Uninstall
   does not automatically erase data; retain or erase according to approved privacy
   policy and use authorized operations, not ad-hoc schema edits.

## 4. Coordinated Starter Kit + Hub + Inqivo release gate

The proposed joint release set is Shared 1.2.0, Hub 1.2.0, Starter Kit 1.0.0-rc.6 (checkout) and
Inqivo 1.0.0-rc.1 (proposed, **not stamped**). Versions alone are not proof of compatible artifacts.

- Run the `Inqivo and Starter Kit coordinated release QA` workflow with the full, unfiltered
  Starter Kit QA suite on **both** U17 and U18. It reuses the existing artifact integrity,
  advisory attribution and browser suite; no existing assertions or timeouts are relaxed.
  Review both jobs and evidence, including any Component Showcase provisioning/SQLite-lock
  failure noted by the reusable workflow. This workflow runs for the relevant Inqivo PRs
  and promotion PRs; dispatch it again on the final approved candidate if necessary.
- Require all four current internal package-host matrix jobs to pass. In addition to cold
  standalone/coexistence boots, the package-only consumer provisions a separate Starter Kit
  + Hub site without Inqivo, validates absence of its tables/optional schema, adds Inqivo
  against the existing site/database, and checks native Contact Form and Inqivo element
  identities, picker and Block Grid entries with no duplicates or missing original blocks.
  Repeat after removal/reinstall and retain synthetic submission/CRM fixture rows.
- Require the existing Inqivo browser validation, focused Starter Kit integration tests,
  foundation, migrations and general ecosystem CI on the same candidate. The native
  Inqivo editor/picker, published form rendering, submission, admin/role and entitlement
  journeys are complementary to the package-only schema/fixture tests.
- Run the existing `scripts/Validate-StarterKitFreshInstall.ps1` and
  `scripts/Validate-StarterKitContentUpgrade.ps1` for both channels using the exact prior
  published Starter Kit artifact and approved candidate (consult the script arguments).
  Validate actual existing Starter Kit website content, styles, Contact Form and custom
  blocks on a disposable site; the new same-version package-install-order test is not a
  replacement for the prior-release content-upgrade rehearsal.
- Once Shared and Hub are published through their respective reviewed releases, repeat
  the exact published-dependency mode across U17/U18 and SQLite/SQL Server. Then repeat
  all applicable checks on final approved Inqivo and Starter Kit artifacts, including
  authenticated package consumer browser acceptance and the actual Sandbox/connected
  host and operations gates below. Do not infer success from internal builds or a clean
  package install with mock/disabled entitlements.

Record each gate as pass/fail/not run with commit, channel, provider, artifact versions,
workflow run/evidence and limitations. The newly added checks are **Not run on a real
host** until their current CI completes. The joint release is blocked if any required
job or manual acceptance fails or is missing. No package publication is authorized.

## 5. Final owner acceptance record — all gates required

| Gate | Evidence status |
| --- | --- |
| Previous current integration gate (#691) | Five workflows passed; repeat after this PR and subsequent changes. |
| Full Starter Kit browser QA U17/U18 and native package-only install-order lifecycle | **Pending current CI**; inspect both full QA jobs and all four package-matrix results. |
| Starter Kit prior-release content upgrade and exact joint final artifacts | **Not run**; use actual published previous artifact and approved release candidates. |
| Public Shared/Hub package-origin lifecycle, both host channels/providers | **Not run**; exact published Hub and Shared need to be available. |
| Tested production-like host and actual Hub Free/paid/expired/renewed access with retained records | **Not run**; follow [commercial acceptance](COMMERCIAL-ACCEPTANCE.md). |
| Real Stripe Sandbox: recurring and lifetime, refund/replay, cancellation and renewal | **Not run**; follow [local setup](SANDBOX-SETUP.md). |
| Live Stripe one-time feature | **Blocked deliberately**; separate reviewed commercial enablement after Sandbox evidence; no release by removing the existing test-mode fence. |
| Deployment operations, Windows/IIS and Linux, proxy/TLS, key ring, actual multiple nodes | **Not run**; follow [operations](OPERATIONS.md). |
| Accessibility and actual authenticated packed-host review | **Not run**; automated suites do not substitute for wider manual keyboard/contrast/screen-reader review. |
| Package licence scope, source/symbol policy, supported floor, release version/metadata and terms | **Owner approval required**; qualified legal review outstanding. |
| Automatic retention and operator retry | Recommended deferral beyond V1, both remain disabled. Record the owner's explicit release decision. |
| Final artifact, dependency release order, source scan and vulnerability review, marketplace validation | **Pending** until approved RC distribution contract. |

After acceptance the owner alone can approve the narrowly scoped public packaging PR
with the release version, metadata and licence decision. Repeat all affected U17/U18,
clean-package and final-artifact checks on that exact commit. Promote
`feature/inqivo` → `develop` → `main` through reviewed PRs per the repository
release policy; only then, after matching Shared/Hub publication, may the owner create
the approved package-scoped release tag. Do not enable public packing, create a tag,
publish a package, change live catalogue/prices, deploy or close #311 from this draft.

Owner approval date / tested commit / reviewed evidence: **Pending**.
