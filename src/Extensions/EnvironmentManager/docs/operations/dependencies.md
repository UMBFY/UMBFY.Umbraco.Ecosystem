# Dependencies

Build a dependency graph from a snapshot or comparison.

## Views

| Endpoint purpose | Use |
| --- | --- |
| Snapshot dependencies | Graph for one inventory |
| Dependents | Reverse lookup |
| Comparison dependencies | Cross-environment dependency context |
| Missing dependencies | Gaps that would block safe promotion |

## Limits

Node/edge counts are bounded. Oversized graphs return bounded results rather than unbounded memory growth.
