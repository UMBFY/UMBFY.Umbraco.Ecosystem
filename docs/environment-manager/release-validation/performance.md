# Performance

## Unit engine measurements (not live Umbraco artifact load)

| Workload | Bound (tests) | Status |
| --- | --- | --- |
| Compare 100 / 1000 / 10000 items | near-linear | PASS (unit) |
| Drift 100 / 1000 | overhead bounds | PASS (unit) |
| Dependencies 1000 nodes | construct | PASS (unit) |
| Impact 100 / 1000 | &lt;10s / &lt;60s | PASS (unit) |
| Planning 100 / 1000 steps | &lt;15s / &lt;60s | PASS (unit) |

## Live 100 / 1000 / 5000 real artifacts

**NOT MEASURED** in ENV-15 disposable hosts. Do not invent numbers.

Hardware: Cloud Agent VM / GitHub Actions runners (record host when measuring).
