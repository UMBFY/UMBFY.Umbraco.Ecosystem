# Promotion lifecycle

Automated disposable proofs (Validate-EnvironmentManager-Live.ps1):

| Step | Proof | Result |
| --- | --- | --- |
| Snapshot | local / remote | PASS |
| Compare | historical + dual-host | PASS |
| Dependencies | proof/dependencies | PASS |
| Impact | proof/impact | PASS |
| Plan | proof/planning | PASS |
| Approval | proof/approval | PASS |
| Execute | proof/execution | PASS |
| Verify | proof/verification | PASS |
| Recover | proof/recovery | PASS |

Topology: Host A (DEV/source) + Host B (STAGING/target) on isolated SQLite DBs. Production-like multi-node LB is covered by fencing semantics (load-balancing.md), not a separate cloud LB appliance.
