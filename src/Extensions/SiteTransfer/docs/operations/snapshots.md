# Snapshots

Capture a point-in-time inventory of managed schema for an environment.

## Capture

1. Select environment → Snapshots → Capture.
2. Wait for success; inspect item counts and integrity.
3. Retention keeps the latest successful snapshot and prunes older ones per `SnapshotRetentionCount` (default 20; `0` disables pruning).

## Uses

- Comparison source/target baselines
- Drift baselines
- Dependency / impact inputs
- Promotion planning
- Post-deploy verification observation

## Notes

Snapshots describe the **managed schema**, not full database dumps. A push or pull also stores the content it is about, without the files.
