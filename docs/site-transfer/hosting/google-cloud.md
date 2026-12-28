# Google Cloud

| Concern | Status |
| --- | --- |
| Protocol path | Architectural PASS |
| Multi-node | PARTIAL |
| Live cloud proof | **NOT TESTED** |

## Guidance

- Same Site Transfer protocol as other clouds
- Shared Cloud SQL (or equivalent) for fencing/heartbeats
- No GCP SDK dependency in the promotion engine
