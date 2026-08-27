# UMBFY Collaboration 0.1.0 — Release notes

Real-time collaboration awareness for Umbraco CMS **17.x** and **18.x**.

## What's included

- Online collaborator presence in the backoffice (Team Pulse)
- Resource-scoped presence for content and media you can browse
- Editing awareness (viewing / editing / unsaved)
- Ephemeral save and publish change notifications
- Conflict risk awareness (no hard locks; no default save blocking)
- Optional Redis for multi-node / load-balanced hosts (off by default)

## Requirements

- Umbraco CMS 17.x or 18.x
- .NET host matching your Umbraco version
- Redis only when `UMBFY:Collaboration:Distributed:Enabled` is `true`

## Install

```bash
dotnet add package UMBFY.Umbraco.Collaboration --version 0.1.0
```

See [installation.md](installation.md) and [configuration.md](configuration.md).

## Privacy (summary)

Collaboration is awareness-only and ephemeral. It does not store activity history, analytics, or productivity metrics. Presence expires via TTL / disconnect cleanup. See [privacy-security.md](privacy-security.md).

## Upgrade

First public package line — no prior nuget.org upgrade path. See [upgrade.md](upgrade.md).

## Uninstall / rollback

See [uninstall.md](uninstall.md) and [rollback.md](rollback.md).
