# Fresh bootstrap

## Supported path

1. Initialized Umbraco target (empty/near-empty managed schema)
2. Same application binaries / property editors as source
3. Preview → plan → approve → execute → verify

## Automated evidence

| Scenario | Result |
| --- | --- |
| ENV-12 dashboard bootstrap preview/plan (synthetic empty target) | PASS |
| ENV-15 dual-host bootstrap execute against Host B | **CONDITIONAL** — validation host uses Umbraco **Clean** starter kit, which exceeds `BootstrapNearZeroManagedItemThreshold` (2). Candidate gate correctly blocks. |

## Manual / next automation

Run bootstrap execute against an initialized Umbraco host **without** Clean (or other starter-kit schema), then:

```powershell
# After Host A is seeded and Host-Empty is at RuntimeLevel.Run:
POST …/live-validation/proof/bootstrap-execute
```

Expected: preview candidate → plan → approve → execute → verify PASS.
