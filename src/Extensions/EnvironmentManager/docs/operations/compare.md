# Compare

Compare two snapshots (typically two environments) to produce structured differences.

## Steps

1. Comparisons → pick source and target → create comparison.
2. Review added / changed / removed items and field-level differences.

Snapshots are not a step you have to remember. When a comparison asks for the latest successful
snapshot and a side has none, one is captured for it first. An existing snapshot is reused, so
comparing twice does not re-read the environment and the second comparison sees the same state as
the first. To compare a specific earlier state, name its snapshot id: a named snapshot is never
replaced by a fresh capture.

If a capture fails, the comparison says which environment and why — usually the endpoint being
unreachable or an inbound key that is no longer valid — rather than reporting that the environment
has no snapshot.

## Safety

Compare is read-only. It does not mutate either environment.

## Limits

Large inventories are bounded (`DefaultMaxComparisonSnapshotItems`, field difference caps). Incomplete captures surface as incomplete comparison results rather than silent success.
