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

## Disclosure

Dashboards, audits, and diagnostics never return API key plaintext or license private material.
