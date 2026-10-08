# Docker / Kubernetes

| Concern | Status |
| --- | --- |
| Docker disposable live proof (heartbeat + fencing) | **PASS** (ENV-13) |
| Kubernetes multi-node | PARTIAL (architecture) |
| Live K8s certification | **NOT TESTED** |

## Guidance

- Prefer shared SQL Server; avoid SQLite for multi-replica writes
- Set stable `NodeInstanceIdentity` via pod name / downward API when possible
- Redis is not required for Environment Manager coordination
