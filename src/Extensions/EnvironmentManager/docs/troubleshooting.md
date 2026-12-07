# Troubleshooting

Start with **Setup → Check readiness** (`GET …/umbfy/environment-manager/setup/readiness`). Each
finding names the fix and links to the screen that applies it, which covers most of the table below.

## Package / UI

| Symptom | Check |
| --- | --- |
| Section missing | Package installed, site restarted, user has section access |
| Setup stuck | Open readiness — it lists exactly what is missing. Steps complete themselves from server state |
| A Settings field is read-only | That key is pinned in configuration. The field names its source; change it in appsettings or remove it to manage it here |
| Settings save rejected with `SettingPinnedByConfiguration` | Same cause: configuration wins over the backoffice by design |
| Saved settings appear not to apply | Identity, type, timeouts and policy apply immediately. If a value is unchanged, check whether configuration pins it |
| Empty dashboard | Environments registered? Diagnostics failing? |

## Pairing

| Symptom | Check |
| --- | --- |
| `PairingCodeMalformed` | Copy the whole code including the `UMBFY-EM1.` prefix; a truncated paste cannot be decoded |
| `PairingCodeExpired` | Codes last 60 minutes by default — generate a new one |
| `PairingCodeVersionMismatch` | The two environments run incompatible package versions; upgrade both, then re-issue |
| `PairingSelfReference` | The code was issued by the same environment redeeming it. Generate it on the other site |
| `PairingEndpointRejected` | Endpoint policy: use HTTPS off-localhost, and enable private-network endpoints for VNet/Docker peers |
| A previously paired site stopped authenticating | The inbound key was rotated. Re-share a code and redeem it on each managing environment |
| Code generated on a loopback URL | Override the base URL with the host peers actually call |

## Connectivity

| Symptom | Check |
| --- | --- |
| Unauthorized | Rotate/sync API keys; header `X-UMBFY-EM-ApiKey` |
| IdentityMismatch | Align the identity in Settings with the expected remote identity on the registration |
| Timeout | Network/TLS/firewall; raise the connection timeout in Settings (max 60s) |
| Private IP blocked | Turn on "Allow private-network endpoints" (Settings → Transport and safety) |
| Incompatible | Both peers on protocol v1 compatible builds |

## Licensing

| Symptom | Check |
| --- | --- |
| Paid action denied, Hub down | Activate a valid signed license; Hub outage does not grant paid |
| Activation rejected | Product id, expiry, RS256 kid/signature |
| Unexpected Free | Cleared license, expired envelope, unknown edition |

## Promotion / recovery

| Symptom | Check |
| --- | --- |
| Not eligible | Approval state, fingerprint, staleness, preflight |
| TargetDeploymentLocked | Another deployment holds the fence; wait or investigate RecoveryRequired |
| PartiallyApplied | Do not blind retry — assess recovery |
| Verified mismatch | Inspect verification findings; schema may need recovery |
| Topology blocked | Confirm cluster membership or relax confirmed-topology requirement knowingly |

## Multi-node

| Symptom | Check |
| --- | --- |
| Partial topology | Heartbeats present but LB membership incomplete |
| Cache not converged | Schema verified but node heartbeats incomplete — wait/retry readiness |
