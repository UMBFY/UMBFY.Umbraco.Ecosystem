# Security

## Deny by default

Remote mutation is denied unless every gate passes: immutable plan, approval, eligibility, revalidation, lock/fence, and supported mutation matrix.

## Secrets

| Secret | Protection |
| --- | --- |
| Outbound API keys | ASP.NET Core DataProtection; never plaintext columns |
| Inbound `RemoteApiKey` | Configuration / user-secrets / environment variables |
| Inbound key generated in the backoffice | ASP.NET Core DataProtection; plaintext shown once, never re-displayed |
| Signed license envelope | Stored for offline validation; not an API key |

Backoffice-owned settings are stored as non-secret JSON in `umbfyEnvironmentManagerLocalSettings`.
Secrets never go there: `RemoteApiKey`, `AllowUnauthenticatedRemoteReads`, `TrustTestLicenseKey`
and `LiveValidation` stay configuration-only, and inbound keys stay in the protected credential store.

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

## Pairing codes

A pairing code embeds the issuing environment's base URL, identity, type, protocol version, and
**inbound API key**. It is therefore a credential:

- Issuing and redeeming both require a backoffice administrator.
- Codes expire — 60 minutes by default, 24 hours maximum.
- Only the fingerprint is logged, never the code or the key.
- Issuing reuses the existing inbound key rather than rotating it, so a code cannot silently break
  environments that are already paired. Rotate deliberately in Settings when a key may have leaked.
- Redeeming applies the same endpoint policy as manual registration (no plain HTTP off-localhost,
  no private ranges unless explicitly allowed, no metadata/link-local hosts) and refuses a code
  issued by the redeeming environment itself.
- Send a code over a channel you trust, the way you would any other credential.

## Network

`RemoteEndpointValidator` blocks URL-embedded credentials, non-localhost HTTP (unless allowed), link-local/metadata hosts, private ranges (unless allowed), and DNS-resolved private/metadata addresses. TLS validation remains enabled.

## Authorization

- Management APIs require backoffice authentication
- License activate/clear requires administrator
- Settings writes and both pairing endpoints require administrator
- Promotion/recovery permission gates apply (`UMBFY.EnvironmentManager.*`)
- Actor identity comes from authenticated context — clients cannot spoof actors in recovery/approval payloads

## Multi-node fencing

Stale coordinators that lose their lease fail fence validation and must not continue mutating.

## Disclosure

Dashboards, audits, and diagnostics never return API key plaintext or license private material.
