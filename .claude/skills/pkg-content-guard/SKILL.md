---
name: pkg-content-guard
description: Working on UMBFY.Umbraco.ContentGuard (src/Extensions/ContentGuard): dependency index and scanners, reference providers, Where Used, Safe Delete, Publish Guard, Content Health, multilingual validation, impact, realtime refresh. Use for any change there or when adding support for a custom property editor's references.
---

# Content Guard

Knows what references what, and uses that to protect deletes and publishes. Docs: package `README.md`,
`src/Extensions/ContentGuard/docs/CUSTOM-PROPERTY-EDITOR-REFERENCES.md`, release docs in the package `docs/`.

## Structure (`UMBFY.Umbraco.ContentGuard/`)

| Area | Folder |
| --- | --- |
| Durable dependency index (tables `umbfyContentGuardDependency`, `umbfyContentGuardIndexMeta`), bootstrap, rebuild coordinator | `Dependencies/Index/` |
| Reference extraction pipeline, provider registry, JSON/UDI fallback | `Dependencies/References/`, `Dependencies/Scanners/` |
| Decisions | `Policy/` (`ContentGuardPolicyEvaluator`, reason codes, `ContentGuardIndexTrust`) |
| Features | `WhereUsed/`, `SafeDelete/`, `PublishGuard/`, `ContentHealth/`, `Impact/`, `Findings/` |
| Realtime UX refresh (SignalR) | `Realtime/` |

## Invariants

- **An incomplete or unhealthy index never silently permits** a delete or publish: the evaluator returns
  `IndexUnhealthy`/fails closed according to policy (Warn / RequireConfirmation / Block).
- Confirmation tickets are single-use and fingerprint-bound; TTL from config.
- Authorisation-aware: restricted items can influence decisions without exposing their details.
- Existing sites are indexed automatically on install; incremental saves keep it current. Never require editors to re-save.
- External URLs are not dependencies. Third-party editors are supported only through a registered provider
  (`AddContentGuardReferenceProvider<T>()`) or the documented generic fallback.
- Realtime is UX only; Management APIs are authoritative. No multi-node SignalR scale-out configured by this package.

## Known interaction

On fresh installs with the Starter Kit, Publish Guard used to cancel the starter Home publish while the index was
still initialising (IndexUnhealthy). Fixed as an ordering change: `PublishGuardService` initialises an index that has
**never** been built and waits up to `PublishGuard:IndexInitializationWaitSeconds` (default 60) before deciding, then
judges on real dependency data. An index with a recorded error is never rebuilt by the guard, a rebuild that does not
finish in time still refuses the publish, and `0` restores the immediate decision. Keep it that way: no fix here may
permit a publish the index refuses.

## Tests

`src/Extensions/ContentGuard/tests/UMBFY.Umbraco.ContentGuard.Tests` and `.Umbraco17.Tests`. New reference support
needs scanner tests for nested Block Grid/List, cultures, and invariant/variant values.
