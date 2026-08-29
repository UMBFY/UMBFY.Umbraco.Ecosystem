# UMBFY Collaboration 1.0.0

Final V1 release of **UMBFY.Umbraco.Collaboration** for Umbraco CMS **17.x** and **18.x**.

## Package

| Field | Value |
| --- | --- |
| Package | `UMBFY.Umbraco.Collaboration` |
| Version | `1.0.0` |
| Supported Umbraco | 17.x, 18.x (`[17.0.0,19.0.0)`) |
| License | MIT |

## V1 feature summary

- Real-time presence for authenticated backoffice users
- Team Pulse header awareness
- Content and Media resource awareness
- Viewing / Editing / UnsavedChanges indicators
- Save and publish change notifications
- Conflict Guard (remote change / conflict risk awareness; no hard locking)
- Optional Redis for multi-node hosts (**off by default**)
- Security and privacy hardening (authorized resource access, privacy display options)

## Redis

Redis / distributed mode is **optional and default-off**. Enable only when running multi-node hosts. See [redis.md](redis.md) and [multi-node.md](multi-node.md).

## Security / privacy

Collaboration scopes resource events to authorized sessions, avoids disclosing unauthorized resource identity, and supports privacy controls such as resource name and editing-state visibility. See [privacy-security.md](privacy-security.md).

## Stabilization included from RC

- Post-login / first-load SignalR race: Collaboration no longer stays “unavailable” until refresh when hub start races auth token readiness or duplicate connect attempts

## Deferred / not in V1

These items are **not** shipping in 1.0.0:

- Activity history
- Ecosystem SDK
- Comments / mentions
- Live Tree Presence
- AI features

Also out of scope for V1: Google Docs–style co-edit, hard locking, and workflow features.

## Upgrade

From `1.0.0-rc.1` or `0.1.0`: install `1.0.0` over the previous package. See [upgrade.md](upgrade.md).

## Publish

Human approval required. Do not publish from CI without explicit sign-off.
