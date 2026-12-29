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
certification. Development packed upgrade subsequently passed on both channels/providers in [#599](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/pull/599); farm acceptance passed in [#596](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/pull/596). Final candidate validation and release approval remain pending.

## Packaged SQLite and SQL Server upgrade and restart gate (V2 preview)

Run the exact candidate artifact, not a project-reference host:

```powershell
pwsh ./scripts/Pack-Extension.ps1 -Name Collaboration
pwsh ./scripts/Validate-Collaboration-Distribution.ps1 -SkipPack
# Or run the new gate independently:
pwsh ./scripts/Validate-Collaboration-PackagedHost.ps1 -NupkgPath ./artifacts/packages/Collaboration/UMBFY.Umbraco.Collaboration.2.0.0-preview.2.nupkg
```

The gate restores the released **1.0.2** from NuGet.org and the exact candidate from a mapped local feed using separate fresh package caches, with no Collaboration project reference. The previous release succeeded in [release workflow 41676045806](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/actions/runs/41676045806). Each channel/provider runs five separate processes against disposable databases: candidate fresh install and restart; previous install with native content; candidate upgrade of that same database and restart. The candidate checks all V2 migration tables; published and draft native content by original GUID; existing file-backed presence/privacy settings; native save and publish; durable discussions, replies, assigned task fields, read/unread/dismissed inbox state, recipient isolation, personal preferences and activity metadata/policy. Restart must not duplicate the discussions. V1 has only process-local Hub overrides, so those are not claimed to survive; the fixture uses durable file configuration. V1 has no durable Collaboration discussions to migrate; V2-to-V2 additive migrations continue to be tested in the real database host suite. The script verifies the restored candidate hash and records source commit, prior/candidate SHA256 and each phase result in `artifacts/collaboration-packaged-host/evidence/`.

The existing distribution gate runs SQLite (default); the dedicated SQL Server jobs run both channels with an isolated
loopback service. To run the SQL gate locally, set `COLLABORATION_UPGRADE_SQLSERVER_CONNECTION` in your environment
to a **disposable** loopback SQL Server master connection (no site database), then invoke the same command with
`-Provider SqlServer`. Two randomly named databases per channel are created and removed in the cleanup phase; native
rows are independently checked in the designated database. The SQL evidence is under
`artifacts/collaboration-packaged-host-sqlserver/evidence/`. Never run against a customer instance.

These are release gates; previous successful development runs do not substitute for all four channel/provider records at the approved final candidate.
Two-node Redis/SQL upgrade is covered separately by the packaged farm gate; existing source-host tests are not a
substitute. Retention cleanup and authorized browser behavior remain separate checks. No publishing is performed.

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
