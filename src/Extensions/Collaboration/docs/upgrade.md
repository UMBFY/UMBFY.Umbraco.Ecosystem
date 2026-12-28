# Upgrade

## Current durable Collaboration upgrade

The discussion, task, block-anchor and inbox-preference releases introduce additive database migrations. Presence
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
