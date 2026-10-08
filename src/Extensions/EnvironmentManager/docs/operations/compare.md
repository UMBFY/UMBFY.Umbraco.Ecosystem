# Compare

Compare two snapshots (typically two environments) to produce structured differences.

## Steps

1. Ensure fresh snapshots for source and target.
2. Comparisons → create comparison.
3. Review added / changed / removed items and field-level differences.

## Safety

Compare is read-only. It does not mutate either environment.

## Limits

Large inventories are bounded (`DefaultMaxComparisonSnapshotItems`, field difference caps). Incomplete captures surface as incomplete comparison results rather than silent success.
