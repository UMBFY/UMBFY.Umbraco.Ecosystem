---
name: pkg-site-transfer
description: Working on UMBFY.Umbraco.SiteTransfer (src/Extensions/SiteTransfer): environment registry and connectivity, schema snapshots, compare/drift, dependency impact, promotion planning/approval/execution/verification, recovery, bootstrap, cluster awareness, licensing editions. Use for any change there, especially anything that mutates schema or talks to a remote environment.
---

# Site Transfer

Was called Environment Manager. Tables, migration states, the data protection purpose and licence feature keys keep
that name; do not "fix" them (ADR-0033).

Compare → Plan → Approve → Execute → Verify (→ Recover) for Umbraco **schema** (document/element/data types,
templates, dictionary, languages) across Local/Dev/Staging/Production. Version `1.0.0-rc.1`. Docs:
`src/Extensions/SiteTransfer/docs/` (`ARCHITECTURE.md`, `security.md`, `licensing.md`, `ENV-00..14.md`).

## Structure (`UMBFY.Umbraco.SiteTransfer/`)

`Domain/` (Environments, Connection, Snapshots, Comparison, Drift, Dependencies, Impact, Planning, Approval,
Execution, Verification, Recovery, Bootstrap, Cluster, …) · `Contracts/` · `Persistence/` · `Security/` ·
`Remote/` (`HttpRemoteEnvironmentClient`) · `Safety/` · `Mutations/` (`LocalUmbracoSchemaMutationAdapter`) ·
`Services/` · `Api/` (+ `Api/Remote/` protocol) · `Licensing/` · Hub integration folders · `Client/`.

## Invariants (security-critical)

- **Deny by default.** `IRemoteMutationGateway` has one implementation, `DenyRemoteMutationGateway`. Mutation happens
  only through the local adapter after every gate passes: immutable plan, approval, eligibility, revalidation,
  lock/fence, supported mutation matrix.
- Environment identity is the **local GUID**; endpoint URLs are mutable references, never identity. Remote logical
  identity is separate and used for mismatch detection. `EnvironmentType.Production` is explicit and gets extra safeguards.
- Outbound credentials are Data Protection–protected (`umbfyEnvironmentManagerCredentials`); never logged or returned.
- **Who may change a site** is that site's decision (ADR-0032): `InboundAccessResolver` gives `Deploy` only for the
  deploy key while `AllowInboundDeployments` is on. Management endpoints check `SiteTransferPermissions`.
- **Deploying in one call** is `EnvironmentDeployService`; it runs the same plan, approval, execution and verification
  services. `DeploymentRule` per target type decides who approves, never whether there is an approval on record.
- Content and media are deployed (ADR-0032) through the same plan, steps and verification as schema. Files are staged in
  `umbfy-replaced` and put in place by the step itself. No members or users, binary deployment or database restore.
- Capture and inspect must build an item with the same `Map` function, or its fingerprint precondition can never pass.
  What Umbraco changes by itself when something is deleted goes in `SchemaLinks`.
- Licensing: Free capabilities work without Hub; paid ones need a valid RS256 licence or a Hub licence with a mapped
  edition. Site counting uses **logical environments**, not nodes. Test public key (`env14-public-test.pem`) is
  trusted only outside Production (`SiteTransferTrustedKeys`).
- Multi-node aware: work that must run once uses the cluster/lock mechanisms, never "first node wins" assumptions.

## Tests

`src/Extensions/SiteTransfer/tests/UMBFY.Umbraco.SiteTransfer.Tests`, `.Umbraco17.Tests`, `.ArchitectureTests`, the
Docker two-environment harness `tests/SiteTransfer/Docker` (test-only), and scripts
`Validate-SiteTransfer-{CleanInstall,Live,Production}.ps1`. Any new mutation type needs: matrix entry, plan
validation, execution, independent verification, recovery assessment, and tests for each gate refusing.
