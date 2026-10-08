# Upgrade guide

## To 1.0.0-rc.1

1. Update the PackageReference to `1.0.0-rc.1`.
2. Restart the site; allow package migrations to run.
3. Re-verify remote connections (protocol remains v1).
4. If using paid features, activate a signed license ([license activation](getting-started/license-activation.md)).
5. Confirm Free features still work with Hub offline.

## From earlier ENV phase builds

| From | Notes |
| --- | --- |
| ENV-00/01 foundation | Migrations chain through connectivity, snapshots, compare, drift, … recovery, cluster |
| Pre-licensing builds | Entitlement checks begin denying paid ops without a license — expected |
| Multi-node | Ensure fencing columns exist post-migration; confirm heartbeats |

## Configuration deltas worth reviewing

- `NodeInstanceIdentity`
- `HostingProvider`
- `AllowPrivateNetworkEndpoints`
- `RequireConfirmedClusterTopologyForMutation`

## Rollback

Standard Umbraco package downgrade practices apply. Do not partially roll back database migrations without a restore plan. License envelopes remain on disk/store until cleared.
