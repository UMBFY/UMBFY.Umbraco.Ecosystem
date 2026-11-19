# Installation

## NuGet

```bash
dotnet add package UMBFY.Umbraco.EnvironmentManager --version 1.0.0-rc.1
```

Or PackageReference:

```xml
<PackageReference Include="UMBFY.Umbraco.EnvironmentManager" Version="1.0.0-rc.1" />
```

Consumers do **not** need Node.js. The backoffice client ships as static web assets.

## Restart & migrate

Restart the site. Package migrations create the Environment Manager tables automatically.

## Configure — nothing to edit in appsettings

Install, restart, then open **Environment Manager → Settings**. Identity, environment type,
transport policy, timeouts, retention, and promotion routes are all editable from the backoffice
and apply immediately — no application restart, no JSON editing.

The first screen also offers a suggested identity derived from the application and hosting
environment name (for example `ACME-WEB-PRODUCTION`), so a new install needs one click.

## Configuration file (optional, for infrastructure-as-code)

Everything the backoffice owns can instead be pinned in configuration. Configuration always wins:
a pinned key shows in Settings as read-only with its source named, and a backoffice save that
would change it is rejected rather than silently ignored.

```json
{
  "UMBFY": {
    "EnvironmentManager": {
      "Enabled": true,
      "LocalIdentity": "PROD",
      "LocalEnvironmentType": "Production"
    }
  }
}
```

Precedence: **configuration → backoffice (database) → package default**.

| Setting | Owned by | Purpose |
| --- | --- | --- |
| `Enabled` | configuration | Master switch |
| `LocalIdentity` | either | Stable logical environment identity advertised to peers |
| `LocalEnvironmentType` | either | Explicit type (`Local`, `Development`, `Staging`, `Production`, …) — never inferred from URL |
| `NodeInstanceIdentity` | either | Optional stable per-node id for load-balanced instances (auto-detected on Azure) |
| `AllowHttpForLocalhost` | either | Permit plain HTTP to loopback for local development |
| `AllowPrivateNetworkEndpoints` | either | Permit private-range peers (VNet, Docker network). Off by default |
| `ConnectionTimeoutSeconds` | either | Outbound probe timeout (1–60) |
| `SnapshotRetentionCount` | either | Snapshots kept per environment (0 disables pruning) |
| `RequireConfirmedClusterTopologyForMutation` | either | Block promotion on partial topology confidence |
| `RemoteApiKey` | configuration only | Optional inbound key. Generating one in Settings is the easier path |
| `AllowUnauthenticatedRemoteReads` | configuration only | Development only; never enable off a developer machine |
| `TrustTestLicenseKey`, `LiveValidation` | configuration only | Test and proof fixtures; never production |

Inbound credentials do **not** have to live in configuration: generate (or rotate) an inbound key
in **Settings → Connecting environments**, or let a pairing code create one for you. Stored keys
are protected at rest and accepted alongside a configured `RemoteApiKey`.

## Verify

1. Open the backoffice → **Environment Manager**.
2. Run **Setup → Check readiness** (or `GET …/umbfy/environment-manager/setup/readiness`).
   Every finding names the fix and links to the screen that applies it.

## Install on every environment

Install the package on **each** Umbraco environment you will connect. One identity per logical
environment: nodes behind a load balancer share an identity; different environments never do.
