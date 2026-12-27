# ENV-04 — Environment Drift Detection & History

ENV-04 detects and records drift against an **explicit baseline**.

> ENV-04 detects and records drift. It cannot modify, synchronize, restore, or deploy changes to an environment.

## Definition

Drift means the current state of an environment differs from its explicitly established expected/reference state.

```text
Expected Baseline Snapshot
        ↓
ENV-03 Comparison Engine  ← reused; no second comparison implementation
        ↓
Drift Evaluation
        ↓
Findings + History
```

## Direction

Drift evaluation uses:

- **Source (Expected)** = baseline snapshot
- **Target (Current)** = current snapshot

ENV-03 Added/Removed are inverted into drift finding states so that:

| Finding | Meaning |
| --- | --- |
| Added | Present in current, missing from expected |
| Removed | Present in expected, missing from current |
| Modified | Present in both; fingerprints differ |

## Baseline

- Explicit only (`Set Current Snapshot as Baseline`)
- Requires Completed, integrity-valid, compatible snapshot for the same environment
- Never silently replaced by capture/compare/restart
- History retained (`BaselineHistory` with `SupersededUtc`)
- Identity safety: if verified remote identity changes, drift checks fail until baseline is re-established

## Drift states

`Clean` · `Drifted` · `Conflict` · `Unknown` · `Failed`

Operational failures are never reported as `Clean`.

## Finding lifecycle

`Active` → `Acknowledged` (optional) → `Resolved`

- Repeated checks update `LastDetectedUtc` on the same signature
- Disappearance → `Resolved` + `ResolvedUtc` (history kept)
- Recurrence after resolve → new occurrence linked via `PreviousFindingId` (`DriftReopened`)
- Acknowledgement does **not** mean resolution or Clean

Finding signature derives from environment + baseline lineage + kind + logical identity + difference state + field paths.

## Severity

Levels: `Info` · `Low` · `Medium` · `High` · `Critical`

Implemented via `IDriftSeverityEvaluator` / `RuleBasedDriftSeverityEvaluator`.

> ENV-04 severity is preliminary drift classification, not full deployment impact analysis (ENV-06).

## Persistence

Migration: `environment-manager-drift-v5`

Tables:

- `umbfyEnvironmentManagerBaselines`
- `umbfyEnvironmentManagerBaselineHistory`
- `umbfyEnvironmentManagerDriftChecks`
- `umbfyEnvironmentManagerDriftFindings`
- `umbfyEnvironmentManagerDriftEvents`

Snapshot retention protects baseline/drift-referenced snapshots.

## API

- `GET/POST /environments/{id}/baseline`
- `GET /environments/{id}/baseline/history`
- `POST /environments/{id}/drift/check`
- `GET /environments/{id}/drift`
- `GET /environments/{id}/drift/history|findings|events`
- `GET /drift/checks/{id}`
- `GET /drift/findings/{id}`
- `POST /drift/findings/{id}/acknowledge`

## Backoffice

Overview shows connection health and drift separately. Environments UI supports Set Baseline, Check Drift Now, findings, acknowledgement, and timeline. No Fix/Sync/Deploy/Restore actions.

## Capabilities

```text
Identity, Health, CapabilityDiscovery, Snapshot, Compare, Drift
```

## Limitations

- No scheduled background drift (manual Check Drift Now)
- No dependency/impact/promotion/remediation
- Severity is rule-based, not ENV-06 impact analysis

## Next

ENV-05 — Dependency Graph & Missing Dependency Detection
