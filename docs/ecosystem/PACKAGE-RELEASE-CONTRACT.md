# Package release metadata contract (HUB-07)

UMBFY package CI publishes **release intelligence** to the Ecosystem API. The Ecosystem release catalog is the source of truth for update decisions. Customers and Hub never call NuGet/GitHub per request to decide update state.

This contract does **not** install packages, edit customer projects, or restart sites.

## Endpoint

```http
POST /api/ecosystem/v1/releases
X-UMBFY-Release-Token: <secret from Ecosystem:Releases:PublishToken>
Content-Type: application/json
```

When `PublishToken` is empty, the endpoint is disabled.

## Payload

```json
{
  "packageId": "UMBFY.Umbraco.ContentGuard",
  "version": "1.2.0",
  "channel": "Stable",
  "supportedUmbracoRange": "[17.0.0,19.0.0)",
  "minimumHubVersion": "0.1.0",
  "summary": "Improved scanning",
  "changesMarkdown": "- Improved dependency scanning",
  "fixesMarkdown": "- Fixed false positives",
  "breakingChangesMarkdown": null,
  "upgradeNotesMarkdown": null,
  "changelogUrl": "https://docs.umbfy.com/content-guard/changelog",
  "packageDownloadUrl": null,
  "nugetPackageId": "UMBFY.Umbraco.ContentGuard",
  "isSecurityUpdate": false,
  "isCritical": false,
  "isBreakingChange": false,
  "publishImmediately": true
}
```

## Rules

| Field | Notes |
|---|---|
| `packageId` | Stable UMBFY package id (same as Hub registry / NuGet id today). |
| `version` | Semantic version (`1.2.3`, `1.3.0-preview.1`). Compared with NuGet Versioning — never raw strings. |
| `channel` | `Stable` (default customer) or `Preview` (explicit opt-in). |
| `supportedUmbracoRange` | NuGet version range, e.g. `[17.0.0,18.0.0)`, `[18.0.0,19.0.0)`. |
| `minimumHubVersion` | Optional. Omit/null = unrestricted. |
| `publishImmediately` | `true` publishes; `false` stores Draft (not customer-visible). |

## Identity immutability

Once Published / Deprecated / Withdrawn, `packageId` + `version` cannot change. Safe metadata (release notes) may be corrected. Binary changes require a new version. Withdraw rather than mutate.

## Authentication

Configure `Ecosystem:Releases:PublishToken` via secret configuration (environment / Key Vault). Do not commit production tokens.

## Read APIs

- `GET /api/ecosystem/v1/packages/{packageId}/releases`
- `GET /api/ecosystem/v1/packages/{packageId}/releases/latest`
- `GET /api/v1/installations/{installationId}/updates` (installation auth)
- Portal: `GET /api/portal/v1/organizations/{orgId}/packages/{packageId}/releases`
- Portal: `GET /api/portal/v1/organizations/{orgId}/installations/{id}/updates`

Draft and Withdrawn releases are never recommended. Deprecated releases may appear historically but are not suggested for upgrade.
