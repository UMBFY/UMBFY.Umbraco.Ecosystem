# IIS / ARR

| Concern | Status |
| --- | --- |
| Protocol path | Architectural PASS |
| Multi-node | PARTIAL |
| Live cloud proof | **NOT TESTED** |

## Guidance

- Terminate TLS at ARR; Environment Manager still expects HTTPS peer URLs (except localhost)
- Shared SQL + Data Protection across farm nodes
- ARR affinity optional; fencing is DB-based
