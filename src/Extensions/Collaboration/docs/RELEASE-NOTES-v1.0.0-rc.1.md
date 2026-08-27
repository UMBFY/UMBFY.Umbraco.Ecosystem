# UMBFY Collaboration 1.0.0-rc.1

Final V1 release candidate for Umbraco CMS 17.x and 18.x.

## Highlights

- Real-time presence, resource awareness, editing indicators, change notifications, Conflict Guard, and Team Pulse
- Optional Redis for multi-node hosts (off by default)
- NuGet package `UMBFY.Umbraco.Collaboration` with compiled App_Plugins only

## Fixes in this RC

- Post-login / first-load race: Collaboration no longer stays “unavailable” until refresh when SignalR start races auth token readiness or duplicate connect attempts

## Not in V1

Activity history, comments, mentions, workflow, public SDK, AI features, live tree decoration, Google Docs–style co-edit, or hard locking.

## Upgrade

From `0.1.0`: install `1.0.0-rc.1` over the previous package. See [upgrade.md](upgrade.md).

## Publish

Human approval required. Do not publish from CI without explicit sign-off.
