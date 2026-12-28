# Shared hosting

| Concern | Status |
| --- | --- |
| Single-node basic use | PARTIAL |
| Multi-node | **BLOCKED** (typical) |
| Live proof | **NOT TESTED** |

## Why

Shared hosting often lacks shared DB writes across instances, background coordination, or private-network controls required for safe multi-node mutation.

Prefer a single logical node or move to dedicated / cloud App Service / containers for Production promotion.
