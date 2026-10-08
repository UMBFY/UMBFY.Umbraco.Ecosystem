# Troubleshooting

## Package / UI

| Symptom | Check |
| --- | --- |
| Section missing | Package installed, site restarted, user has section access |
| Setup stuck | Complete prior wizard steps; inspect setup state API |
| Empty dashboard | Environments registered? Diagnostics failing? |

## Connectivity

| Symptom | Check |
| --- | --- |
| Unauthorized | Rotate/sync API keys; header `X-UMBFY-EM-ApiKey` |
| IdentityMismatch | Align `LocalIdentity` and expected remote identity |
| Timeout | Network/TLS/firewall; increase `ConnectionTimeoutSeconds` (max 60) |
| Private IP blocked | `AllowPrivateNetworkEndpoints` |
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
