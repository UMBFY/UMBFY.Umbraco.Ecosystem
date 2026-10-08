# Fresh bootstrap

## Supported path

1. Initialized Umbraco target (empty/near-empty managed schema)
2. Same application binaries / property editors as source
3. Preview → plan → approve → execute → verify

## Automated evidence

| Scenario | Result |
| --- | --- |
| ENV-12 dashboard bootstrap preview/plan (synthetic empty target) | PASS |
| ENV-15 dual-host bootstrap execute against seeded Host B | CONDITIONAL — Host B is not near-empty after ENV-03 seeds; may FAIL candidate gate (recorded honestly) |

## Manual / next automation

Start a dedicated third disposable host with a fresh DB (no comparison extras) and run `proof/bootstrap-execute` against it.
