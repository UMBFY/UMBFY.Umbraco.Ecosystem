# Changelog

## Unreleased

### Renamed

- **Environment Manager is now Site Transfer.** The package is `UMBFY.Umbraco.SiteTransfer`. The old package was never
  published on nuget.org. If you installed a test build:
  - Replace the package reference, and rename the settings `UMBFY:EnvironmentManager` to `UMBFY:SiteTransfer`. Settings
    under the old name are ignored.
  - Give user groups the **Site Transfer** section and permissions again. Administrators get the section by themselves.
  - Upgrade both sites together, because the addresses they call each other on have changed.
  - Environments, history, stored keys and licences are kept.

### Licensing

- Offline licence keys from UMBFY Admin (`UMBFY1.…`) can be activated. They were refused as "not valid JSON".
- Such a key grants exactly the features of its plan, also when the plan is named like an edition that includes more.
- Such a key works only for its domains: on the site you work on, and on the site that a deployment changes. Licences
  without a domain are not affected.
- The licence page lists only features that a licence decides about.

### Upgrade notes

- **Turn on "Accept deployments" on every site you deploy to** (Settings, or
  `UMBFY:SiteTransfer:AllowInboundDeployments`). It is off by default, also on a site that took deployments
  before. Upgrade the target as well: an older target cannot say that it accepts deployments.
- **Upgrade both sites together.** Snapshots hold more now, so a site cannot compare with an older version, and
  deployments made with an older version cannot be rolled back.
- **Give user groups the new permissions** if people other than administrators use the package. Managing environments,
  approving and rejecting now need one.

### Security

- Managing environments, keys, routes and baselines, and approving or rejecting, asked only for a signed-in user. An
  editor could create this site's key and read it, or approve a production deployment. They now need
  `ManageEnvironments` or `ApprovePromotion`.
- The key to compare with a site could also change it. There are now two keys: one compares, one also deploys, and a
  site only takes deployments while it accepts them.

### Fixed: deploying schema

- **Updating a data type or document type only changed its name and a few property fields.** Settings, groups,
  compositions, templates, allowed types, icon, and added or removed properties were not carried over. They are now.
- A new data type arrived without its settings, and as a Label when the target did not have its editor. It is refused
  now, with the name of the missing editor.
- Updating a language did nothing, and a dictionary item lost its parent.
- A template and a document type with the same alias could be deployed with each other's data.
- **Rolling back a deployment to another site changed the local site.** It changes the target now.
- Deleting or rolling back types that allow each other below them, or that have a composition, stopped half way.

### Changed

- **Deploying is one screen.** Pick the target, look at the changes, deploy. Planning, checks and verification run by
  themselves. The old workflow is still there under **Step by step**.
- **Rules per type of target**: deploy directly (Local, Development), ask to confirm (Testing, Staging) or needs
  approval (Production, Custom). Deletes and critical changes always have to be confirmed.

- **Every feature works without a licence on development hosts** (`localhost`, loopback, `*.localhost`, `*.local`,
  `*.test`), as the Hub says. The licence page then shows "Development site". Live sites need a licence as before, and so does deploying, setting up or recovering a target
  that is not on a development host, also when you start it from localhost.

- **Site Transfer stands in the side navigation of the UMBFY section** when the Hub is 1.1.0 or newer.
  Old links lead there, and user groups stay as they are.

- Its pages have the layout of the UMBFY section: titles as in the navigation, no package icon and version above the
  Overview, and the same width, tiles and empty states.

### Fixed

- Saving one setting cleared the other settings that were saved in the backoffice.
- The settings page said that a promotion without a route is refused. It never was; the text now says what routes do.
- **Sync & Deploy** has its icon.

### Added

- **Push and pull content and media.** "Push to…" and "Pull from…" on pages, media and document types, with what is below
  them, the media they use and the schema they need. See [Push and pull](docs/operations/content.md).
- A warning when an item was edited on the target since it was last deployed there.
- **Permissions for user groups**: manage environments, deploy, approve, verify and roll back.
- A connection code says whether the other site may only compare or also deploy.
- `POST /deploy/preview`, `POST /deploy`, `POST /deploy/approved/{id}` and `GET /deploy/pending`.
- **Backoffice-owned settings.** Identity, environment type, node identity, transport policy,
  connection timeout, snapshot retention, and the cluster-topology guard are editable in
  **Settings** and apply without an application restart. Precedence is
  configuration → backoffice (database) → package default; a key pinned in configuration renders
  read-only with its source named, and a save that would change it is rejected with
  `SettingPinnedByConfiguration` so infrastructure-as-code stays authoritative.
  New endpoints: `GET /settings`, `PUT /settings` (administrator only).
- **One-paste environment pairing.** `POST /pairing/code` on the environment to be read issues a
  short-lived code carrying base URL, identity, type, protocol version, and inbound key;
  `POST /pairing/redeem` on the managing environment registers (or updates) the peer, probes the
  connection immediately, and can create promotion routes in either direction. Re-sharing reuses
  the existing inbound key so already-paired environments keep working. The SSRF endpoint policy,
  registry validation, and deny-by-default mutation model are unchanged.
- **Readiness checks.** `GET /setup/readiness` reports package state, identity and type, inbound
  access key, local registration, peer connectivity and transport, promotion routes, baseline
  snapshot, cluster topology confidence, licence state, and development-only switches left
  enabled — each with the fix next to the finding and a link to the screen that applies it.
  Surfaced in the setup wizard, Settings, and an Overview banner.
- New table `umbfyEnvironmentManagerLocalSettings` (migration `environment-manager-local-settings-v15`).

### Changed

- Setup is now three steps (name this environment → connect another → check readiness). Each step
  performs its work inline and derives completion from server state; the "mark step complete"
  buttons are gone. The standalone Setup page no longer duplicates the wizard.
- Settings is a real configuration screen: identity form with per-field provenance, pairing,
  inbound key generation/rotation, promotion routes, transport and safety toggles, and readiness.
- Environments leads with **Connect environment** (paste a code) and **Share this environment**;
  the full manual form remains available.
- The Sync & Deploy stepper now reflects the workflow stage reported by the compare surface
  instead of being a set of clickable labels that changed nothing.
- Options are consumed through `IOptionsMonitor`, so saved settings take effect immediately.
- API rejections surface the server's `errorCode` and message in the backoffice instead of a bare
  status code.

- New optional `activeOnly` query parameter on `GET …/deployments` (true = in flight, false = terminal,
  omitted = both), and a new `isActive` field on the deployment response model.

- **Installs the UMBFY Hub:** the package now depends on `UMBFY.Umbraco.Hub` (`[1.0.0,2.0.0)`), so the UMBFY section, "Connect UMBFY Account", licences and update checks come with it. Nothing contacts the UMBFY portal until the site is connected.

### Changed

- **Differences are grouped by Umbraco type, and a promotion can be narrowed to some of them.**
  Everything arrived as one flat list, so finding the document type you changed meant reading every
  row, and the plan was always built from the whole comparison. The plan endpoint has always
  accepted `{ mode: "selected", differenceIds }`, matched against each difference's stable key —
  the UI simply never sent it. Items and whole categories can now be ticked, and Create plan
  promotes the selection when there is one. Categories fold away, and the list says when it is
  showing only the first page of a large comparison rather than implying it is the whole set.
- **A difference opens in a sidebar instead of a pane pinned beside the list.** The detail pane took
  half the width of the view and stood empty until something was picked, which is most of the time,
  so the list of differences was squeezed into the other half. The detail is now an Umbraco sidebar
  modal — the backoffice's own answer to "tell me more about this row" — and the list has the full
  width. The comparison-wide dependency counts stayed on the compare screen, where they describe
  what they are about, rather than following one item into its sidebar.
- **The comparison summary reads as five counts of the same kind.** `.conflict` styled both the
  summary badge and the detail-panel alert, so the alert's 2px border and padding inflated the
  Conflicts chip into a mis-sized box next to four small ones. The counts are now equal-width
  cells, a zero is muted rather than competing, and each difference row carries its state as a
  coloured edge instead of one more grey border.
- **Sync & Deploy shows one stage at a time.** Selecting environments, the comparison, the
  differences, the plan, preflight, approval, execution, verification and recovery all rendered in
  one column, so the page answered "everything at once" to the question "what do I do now?". Each
  stage now shows its own work; the chosen pair stays on screen in a compact bar with a way back to
  change it, and the step rail — which looked like four buttons and did nothing — returns to any
  stage already reached. A request to skip ahead is ignored: there is no plan to review before one
  is built.
- **Pairing is the way environments get connected.** "Share this environment" was hidden inside an
  unlabelled "More…" dropdown, while the route beside it opened a form that defaulted Authentication
  to "API key" and then refused to save without one — so the first attempt at adding an environment
  by hand always ended in "API key is required for remote ApiKey authentication." before the
  operator had done anything wrong. Share is now a button of its own, a new environment starts with
  no credential, and the single-environment panel points at pairing with the full form named as the
  fallback for a peer that cannot generate a code.

### Fixed

- **Requests no longer hang now and then on SQLite.** Saving read a row before it wrote; if one of Umbraco's scheduled
  jobs wrote in between, SQLite let the request wait until it timed out. Every save now starts as the writer. Nothing
  changes on SQL Server.
- **A single operator can approve their own promotion.** The approval policy forbids self-approval and
  nothing carried configuration into it, so the evaluator always fell back to its own default: on a site
  with one backoffice user, a promotion they requested could never be approved by anyone and `Approve`
  failed with `SelfApprovalNotAllowed`. The policy is now built from
  `UMBFY:SiteTransfer:Approval` — `RequesterCanApproveOwnPlan` (off by default, so team
  governance is unchanged) plus the three required-approval counts, each floored at `1` so a `0` in
  configuration cannot remove the gate. While self-approval is off, the approval panel says who has to
  approve and which setting changes it, instead of only failing on the click.
- **Comparing no longer fails because an environment has never been snapshotted.** `Compare` resolved
  "the latest successful snapshot" for each side and threw `Source environment has no successful
  snapshot.` when there was none. Whichever direction happened to have one worked, so the apparent
  fix was to swap source and target — which silently compares the wrong way round and then plans a
  promotion in that direction. Comparing with `useLatestSuccessfulSnapshots` now captures a snapshot
  for a side that has none, which is what asking to compare implies. A snapshot that already exists
  is still reused, an explicitly named snapshot id is never replaced by a fresh capture, and a
  capture that fails reports which environment and why instead of a bare "no successful snapshot".
- **A site that has been restarted is no longer mistaken for a cluster.** Node heartbeats live in the
  shared database, so they outlive the process that wrote them. A node past the stale threshold was
  marked Stale but still counted towards the topology for ever, and each application start takes a
  new node identity from the hosting instance id. A single site restarted a few times therefore
  reported itself as a multi-node cluster with Partial confidence, and readiness blocked every
  promotion on a site with no cluster at all. A node silent for more than an hour no longer counts —
  far longer than the stale threshold, so a peer that is merely restarting, deploying or recycling
  still counts and promotion safety does not quietly relax.
- **The local environment shows its own Umbraco version.** It is registered with no endpoint, because
  there is nothing to call: it is this site. Nothing ever probed it, so the one environment a new
  install has appeared on every screen with "—" for its Umbraco version and "—" for when it was last
  checked. The version is in process; it is now recorded at start-up.
- **The dashboard no longer contradicts itself on a fresh install.** `setupIncomplete` records only
  that nobody clicked through the setup guide to the end, and it was counted as a problem: a fresh
  install showed "Needs attention 1" linking to an empty Activity list, and a warning that setup was
  incomplete, next to a readiness badge reading Ready. Whether the guide was finished is now a
  suggestion beside the guide, not a count of problems. "Ready" also had the info tone, which the
  backoffice theme paints the same pink-red as the active tab, so a healthy system announced itself
  in the colour everything else uses for trouble.
- **Sync & Deploy no longer offers a comparison it cannot run.** With one environment registered both
  selects showed it — no target had been chosen, and the select had no empty option to show for that
  — so the screen looked ready and refused to work, and the button was disabled with nothing to say.
  A single-environment install now gets the reason and a way to connect a second environment, on both
  Sync & Deploy and Environments, and Compare says what is missing when it cannot run.
- **Lists no longer page in memory.** Ten NPoco stores (deployments, approvals, promotion plans, drift
  baselines/checks/events, recovery plans/assessments/approvals/executions, credential audits) fetched the whole
  table and then applied `Skip`/`Take` in LINQ, so every request read every row. They now page in SQL with
  `SkipTake`, matching Content Guard, Media Order and the Starter Kit. A regression test fails the build if any
  of them goes back to in-memory paging.
- **Deployment history is reachable.** The Deployments view requested a fixed `take: 100` with no pager, so a
  site with more history simply could not see it. `GET …/deployments` now returns a paged envelope
  (`items` / `total` / `skip` / `take`, the same shape as the Snapshots list) backed by a new
  `CountAsync`, and the view has a real pager with page numbers, an item range and a per-page choice.
  Tabs and the status filter are applied by the server, so they filter the whole history rather than
  whichever rows the current page happened to hold.
- **"Active" is defined once, on the server.** The backoffice kept its own set of in-flight status names which
  had drifted from `DeploymentStatus`: it listed `Queued` and `Cancelling` (neither exists) and omitted
  `Validating`, so a validating deployment was filed under History and never polled for progress. A new
  `DeploymentStatusGroups` is the single definition, exposed as `isActive` on the deployment response and used
  for the Active/History tabs, progress polling and the cancel affordance.
- The status filter is built from the `DeploymentStatus` enum instead of the statuses present on screen, so it
  no longer changes as you page.

### Removed

- Unused `coming-soon` client element and its localisation strings.

## 1.0.0-rc.1

### Security

- The repository test licence key (`env14-test-2026`, whose private key is in source control) is no longer trusted
  everywhere. It is trusted in Development, or in a non-production environment that sets
  `UMBFY:SiteTransfer:TrustTestLicenseKey=true`, and never in Production. A licence signed with it is now refused
  in Production with "Unknown license signing key id".

### Added

- ENV-14 commercial packaging for UMBFY Site Transfer
- Shared UMBFY licensing SDK integration (`Entitlements` / RS256 signed licenses)
- Capability-based entitlement policy (`SiteTransferEntitlementPolicy`) for Free / Professional / Agency / Enterprise
- License activation Management API (`licensing/status`, `licensing/activate`, `licensing/clear`, entitlement probe)
- Offline-capable signed license store — previously activated valid licenses work until expiry without Hub
- Free capabilities available without Hub; Hub unavailability never grants paid access
- Logical-environment site counting model (nodes behind a load balancer do not consume extra licenses)
- Commercial README, marketplace listing metadata, marketplace copy, and consumer documentation set
- Hosting compatibility matrix documenting architectural vs tested status (reuses ENV-13 evidence)

### Fixed

- NuGet packaging no longer declares unpublished `UMBFY.Umbraco.Hub` as a mandatory dependency
- Declares published `UMBFY.Umbraco.Shared` with compatible range `[1.0.0,2.0.0)` so independent installs restore cleanly
- Hub registration helpers moved to Shared so Free capabilities install and run without Hub

### Notes

- Release candidate packaging. Does not claim Marketplace approval, public NuGet publication, or live cloud certification.
- Publish `UMBFY.Umbraco.Shared` before Site Transfer.
- License credentials remain separate from remote Environment API credentials.
- Non-goals unchanged: no content/media sync, no app binary deploy, no full database restore.

## 0.2.0

### Added

- ENV-01 environment registration with connection metadata
- Secure outbound API-key storage via ASP.NET Core DataProtection
- Read-only remote protocol API (`identity`, `health`, `capabilities`)
- Remote connection client with timeout, auth, SSRF, and same-host redirect controls
- Connection status model including Unauthorized, IdentityMismatch, Incompatible
- Management API CRUD + test-connection / health / capabilities
- Backoffice Environments management UI (add/edit/remove/test)
- Protocol version negotiation (`ProtocolVersion = 1`)
- ENV-00 → ENV-01 package migration (`environment-manager-connectivity-v2`)

### Notes

ENV-01 remote communication is read-only. Site Transfer cannot modify a remote Umbraco environment in this phase.

## 0.1.0

### Added

- ENV-00 foundation for UMBFY Site Transfer
- Domain models for environments, capabilities, snapshots, and comparison
- Package-owned environment metadata persistence and migration
- Management API for local environment metadata and safety status
- Backoffice section foundation with Overview and Environments
- Deny-by-default remote mutation safety gate
- Local Hub package discovery registration without requiring Hub connectivity

### Notes

ENV-00 does not perform environment promotion, synchronization, or remote environment mutation.
