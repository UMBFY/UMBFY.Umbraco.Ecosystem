# ADR-0015: The page render path never waits on third parties; privacy by default

- **Status:** Accepted (refined by [ADR-0017](0017-html-embed-opaque-origin.md) for script widgets)
- **Date:** 2026-10-25 (recorded; reinforced in 0.96 Map, 0.97 Embed, 0.100 Instagram)
- **Scope:** Starter Kit (and any package that renders front-end output)

## Context

Third-party APIs are slow, rate limited and sometimes down; visitors' browsers contacting them can need cookie
consent (GDPR). A public page must stay fast and render even when every third party is unavailable.

## Decision

- Rendering reads **local state only**. External data is fetched by background services (on the
  SchedulingPublisher / Single server) into snapshots; renderers read the snapshot (e.g. Instagram `GetCachedFeed`).
- Embeds load on visitor intent: Map is click-to-load by default; video uses privacy-enhanced hosts and a
  click-to-play facade; Safe Embed allows only approved providers in a sandboxed frame.
- Outbound URLs are validated against allow-lists (e.g. `InstagramUrlGuard`, `UmbfyEmbedPolicy`).
- Fonts can be self-hosted; marketing pixels load only after consent.
- Integration secrets stay in configuration or are encrypted with Data Protection (e.g. Instagram tokens); they are
  never rendered, logged or returned by backoffice APIs.

## Consequences

- New integrations need a sync/background design and a snapshot store, not an HTTP call in a mapper.
- Snapshot storage on the file system is per server; multi-server hosting needs shared storage (documented per feature).

## Enforced by

- `Sk100InstagramFeedTests`, `Sk096MapTests`, `Sk097EmbedCodeTests` in `UMBFY.Umbraco.StarterKit.Tests`
- [INSTAGRAM-FEED.md](../../packages/StarterKit/INSTAGRAM-FEED.md), [MAP-LOCATION.md](../../packages/StarterKit/MAP-LOCATION.md), [EMBED-CODE.md](../../packages/StarterKit/EMBED-CODE.md), [MARKETING.md](../../packages/StarterKit/MARKETING.md)
