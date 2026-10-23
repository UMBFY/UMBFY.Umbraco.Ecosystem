# Requirements

## Platform

| Requirement | Notes |
| --- | --- |
| Umbraco CMS 17.x or 18.x | Package range `[17.0.0,19.0.0)` |
| .NET matching the Umbraco host | Same as the site |
| Shared SQL database for multi-node | Required for cluster heartbeats and deployment fencing |
| HTTPS between peers | HTTP allowed for localhost only (configurable) |

## Permissions

- Backoffice access to the Environment Manager section
- Administrator required to activate or clear commercial licenses
- Promotion / recovery use package permission gates (admins allowed in V1)

## Optional

| Component | Role |
| --- | --- |
| UMBFY Hub | Installed with Environment Manager (NuGet dependency); licence context for paid editions. Free needs no portal connection |
| Load balancer | Supported architecturally; membership is never assumed complete from heartbeats alone |
| Redis | **Not required** — coordination uses the shared Umbraco database |

## Non-requirements

- Hub connectivity for Free capabilities
- Cloud vendor SDKs (Azure/AWS/GCP) for schema promotion
- uSync for bootstrap or promotion
