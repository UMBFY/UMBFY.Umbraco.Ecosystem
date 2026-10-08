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

## Configure

Add to `appsettings.json` / environment-specific settings / user-secrets:

```json
{
  "UMBFY": {
    "EnvironmentManager": {
      "Enabled": true,
      "LocalIdentity": "PROD",
      "LocalEnvironmentType": "Production",
      "RemoteApiKey": "<inbound-api-key>",
      "AllowHttpForLocalhost": true,
      "AllowPrivateNetworkEndpoints": false,
      "ConnectionTimeoutSeconds": 15,
      "SnapshotRetentionCount": 20,
      "RequireConfirmedClusterTopologyForMutation": true
    }
  }
}
```

### Important settings

| Setting | Purpose |
| --- | --- |
| `LocalIdentity` | Stable logical environment identity advertised to peers |
| `LocalEnvironmentType` | Explicit type (`Local`, `Development`, `Staging`, `Production`, …) — never inferred from URL |
| `RemoteApiKey` | Inbound key for remote protocol; keep in secrets |
| `NodeInstanceIdentity` | Optional stable per-node id for load-balanced instances |
| `HostingProvider` | Descriptive metadata only — never authorization |

## Restart & migrate

Restart the site. Package migrations create Environment Manager tables automatically.

## Verify

1. Open backoffice → **Environment Manager**.
2. Confirm Overview / Setup loads.
3. Call `GET /umbraco/management/api/v1.0/umbfy/environment-manager/licensing/status` while signed in.

## Install on every peer

Install and configure Environment Manager on **each** Umbraco environment you will register as a peer (source and targets). Shared `LocalIdentity` across nodes of the same logical site; unique identities across different environments.
