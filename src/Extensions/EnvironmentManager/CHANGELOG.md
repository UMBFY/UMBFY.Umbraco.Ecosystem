# Changelog

## Unreleased

### Fixed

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

### Changed

- New optional `activeOnly` query parameter on `GET …/deployments` (true = in flight, false = terminal,
  omitted = both), and a new `isActive` field on the deployment response model.

- **Installs the UMBFY Hub:** the package now depends on `UMBFY.Umbraco.Hub` (`[1.0.0,2.0.0)`), so the UMBFY section, "Connect UMBFY Account", licences and update checks come with it. Nothing contacts the UMBFY portal until the site is connected.

## 1.0.0-rc.1

### Security

- The repository test licence key (`env14-test-2026`, whose private key is in source control) is no longer trusted
  everywhere. It is trusted in Development, or in a non-production environment that sets
  `UMBFY:EnvironmentManager:TrustTestLicenseKey=true`, and never in Production. A licence signed with it is now refused
  in Production with "Unknown license signing key id".

### Added

- ENV-14 commercial packaging for UMBFY Environment Manager
- Shared UMBFY licensing SDK integration (`Entitlements` / RS256 signed licenses)
- Capability-based entitlement policy (`EnvironmentManagerEntitlementPolicy`) for Free / Professional / Agency / Enterprise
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
- Publish `UMBFY.Umbraco.Shared` before Environment Manager.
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

ENV-01 remote communication is read-only. Environment Manager cannot modify a remote Umbraco environment in this phase.

## 0.1.0

### Added

- ENV-00 foundation for UMBFY Environment Manager
- Domain models for environments, capabilities, snapshots, and comparison
- Package-owned environment metadata persistence and migration
- Management API for local environment metadata and safety status
- Backoffice section foundation with Overview and Environments
- Deny-by-default remote mutation safety gate
- Local Hub package discovery registration without requiring Hub connectivity

### Notes

ENV-00 does not perform environment promotion, synchronization, or remote environment mutation.
