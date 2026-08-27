# Upgrade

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

Until a prior distributable exists, treat this gate as **NOT APPLICABLE**.
