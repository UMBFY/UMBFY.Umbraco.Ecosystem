# Security

## Deny by default

Remote mutation is denied unless every gate passes: immutable plan, approval, eligibility, revalidation, lock/fence, and supported mutation matrix.

## Secrets

| Secret | Protection |
| --- | --- |
| Outbound API keys | ASP.NET Core DataProtection; never plaintext columns |
| Inbound `RemoteApiKey` | Configuration / user-secrets / environment variables |
| Signed license envelope | Stored for offline validation; not an API key |

## Network

`RemoteEndpointValidator` blocks URL-embedded credentials, non-localhost HTTP (unless allowed), link-local/metadata hosts, private ranges (unless allowed), and DNS-resolved private/metadata addresses. TLS validation remains enabled.

## Authorization

- Management APIs require backoffice authentication
- License activate/clear requires administrator
- Promotion/recovery permission gates apply (`UMBFY.EnvironmentManager.*`)
- Actor identity comes from authenticated context — clients cannot spoof actors in recovery/approval payloads

## Multi-node fencing

Stale coordinators that lose their lease fail fence validation and must not continue mutating.

## Who may change this site

| Key the other site holds | Accept deployments off (default) | Accept deployments on |
| --- | --- | --- |
| Compare key | Compare | Compare |
| Deploy key, or `RemoteApiKey` | Compare | Compare and deploy |

Turning the setting off stops every peer at once, without replacing keys. Pin it with
`UMBFY:EnvironmentManager:AllowInboundDeployments`; the backoffice cannot change a pinned value.

## Permissions

| Permission (`UMBFY.EnvironmentManager.*`) | Allows |
| --- | --- |
| `ManageEnvironments` | Environments, keys, routes, baselines, setup |
| `ExecutePromotion` | Deploy |
| `ApprovePromotion` | Approve and reject what others asked for |
| `VerifyPromotion` | Check a deployment again |
| `RecoverPromotion` | Roll back |

Administrators have all of them. Settings, pairing and licences stay administrator-only. Comparing is open to every
backoffice user who can reach the section.

## Disclosure

Dashboards, audits, and diagnostics never return API key plaintext or license private material.
