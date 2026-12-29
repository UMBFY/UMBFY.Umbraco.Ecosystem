# Upgrade

## Current durable Collaboration upgrade

The discussion, task, block-anchor, inbox-preference, reservations and optional activity-history releases introduce additive database migrations. Presence
remains ephemeral, but discussions, replies, task assignments, notification preferences and inbox history are durable.
Do not use the historical COL-13 result below as current release evidence.

### Upgrade test — required for release

1. Back up the site's database and configuration; take the site through its normal maintenance procedure.
2. In a disposable copy, install the actual previous supported Collaboration package using the matching Umbraco channel.
   Seed authorized content/media discussions, assigned tasks and read/unread/dismissed notifications where supported.
3. Upgrade to the candidate nupkg with compatible Shared and Hub dependencies. Start the host and verify migrations
   succeed, existing identifiers and stored discussion/task/history data survive, and a clean restart is idempotent.
4. Check preferences default safely for existing editors, the configured retention applies only to eligible read or
   dismissed notifications, unread notifications remain, and normal save/publish and permissions are unchanged.
5. Repeat for SQLite and SQL Server on Umbraco 17 and 18; exercise a two-node deployment with the shared database and
   Redis where applicable. Keep exact source, package hashes and results with the release record.

Merged PR #573 reports migration/store host tests on both supported channels, including SQL Server, and browser
preference/cleanup-policy validation. That is development evidence, not a previous-nupkg-to-current-nupkg upgrade
certification. The packaged upgrade and final release approval remain pending.

## Packaged SQLite and SQL Server upgrade and restart gate (V2 preview)

Run the exact candidate artifact, not a project-reference host:

```powershell
pwsh ./scripts/Pack-Extension.ps1 -Name Collaboration
pwsh ./scripts/Validate-Collaboration-Distribution.ps1 -SkipPack
# Or run the new gate independently:
pwsh ./scripts/Validate-Collaboration-PackagedHost.ps1 -NupkgPath ./artifacts/packages/Collaboration/UMBFY.Umbraco.Collaboration.2.0.0-preview.2.nupkg
```

The gate restores the released **1.0.2** from NuGet.org and the exact candidate from a mapped local feed using separate fresh package caches, with no Collaboration project reference. The previous release succeeded in [release workflow 41676045806](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/actions/runs/41676045806). Each channel runs five separate processes against disposable SQLite databases: candidate fresh install and restart; previous install with native content; candidate upgrade of that same database and restart. The candidate checks all V2 migration tables, existing native content, durable discussion/reply/notification/activity rows, native save and retained site history settings. V1 has no durable Collaboration discussions to migrate; V2-to-V2 additive migrations continue to be tested in the real database host suite. The script verifies the restored candidate hash and records source commit, prior/candidate SHA256 and each phase result in `artifacts/collaboration-packaged-host/evidence/`.

The SQLite gate passed on both channels in merged PR #589. The distribution workflow now also provisions a disposable SQL Server service and requires both database providers on both channels. To run both locally, start a dedicated disposable SQL Server instance on loopback port 1433 and set `COLLABORATION_PACKAGED_SQLSERVER_CONNECTION` in the environment (master connection, database creation/deletion permissions; never a customer server or database). Then run:

```powershell
pwsh ./scripts/Validate-Collaboration-Distribution.ps1 -SkipPack -DatabaseProvider Both
# Or run the SQL Server packaged-host gate independently:
pwsh ./scripts/Validate-Collaboration-PackagedHost.ps1 -NupkgPath ./artifacts/packages/Collaboration/UMBFY.Umbraco.Collaboration.2.0.0-preview.2.nupkg -DatabaseProvider SqlServer
```

SQL Server uses two uniquely named temporary databases per channel, one for fresh/restart and one for previous/upgrade/restart. A native document query against each SQL database guards against a SQLite fallback. The same V2 data and settings assertions run as on SQLite. Databases are cleaned after the scenarios even on failure; the gate accepts only generated database names on a loopback SQL Server, and records cleanup and phase results without connection strings. Expect four evidence files for a full run (two existing SQLite files and two `-sqlserver.json` files); all must report `passed: true` for the same candidate SHA256 and source commit.

SQL Server certification is pending until the new packaged checks pass. Two-node upgrade, load and final approval remain separate release gates; source-host SQL Server tests do not substitute for packaged validation. No publishing is performed.

## Historical V1 evidence (not current)

## COL-13.8 result: NOT APPLICABLE

There is **no prior public distributable** of `UMBFY.Umbraco.Collaboration` on NuGet.org / Umbraco Marketplace to upgrade from.

Evidence:

- First intended public identity is `UMBFY.Umbraco.Collaboration` version `0.1.0` (release candidate validated locally/CI only).
- No `Collaboration/v*` release tags have been published for nuget.org push yet (see repository release workflow; COL-13 does **not** publish).
- Awareness state is ephemeral — no hidden schema migrations are required between builds of this package.

## Future upgrades (when a prior package exists)

When a previous nupkg exists:

1. Install the previous package version into a clean host and boot.
2. Capture presence/config baseline (ephemeral — expect empty after restart).
3. Upgrade the PackageReference to the new version.
4. Restore/build/boot and confirm App_Plugins + hub still load.
5. Confirm no required SQL migrations run for Collaboration awareness.

This was the recorded V1 assumption; the current durable release has the separate mandatory upgrade test above.
