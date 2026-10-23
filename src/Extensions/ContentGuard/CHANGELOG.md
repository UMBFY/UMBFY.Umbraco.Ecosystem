# Changelog


## Unreleased

### Changed

- **Installs the UMBFY Hub:** the package now depends on `UMBFY.Umbraco.Hub` (`[1.0.0,2.0.0)`), so the UMBFY section, "Connect UMBFY Account", licences and update checks come with it. Nothing contacts the UMBFY portal until the site is connected.

### Added
- Universal property reference provider architecture (contracts, registry, resolver, generic JSON/UDI fallback).
- Public `AddContentGuardReferenceProvider<T>()` registration for custom/third-party editors.
- Developer docs: `docs/CUSTOM-PROPERTY-EDITOR-REFERENCES.md`.

### Fixed
- Multi URL Picker `unique: null` / wrong JSON token kinds no longer throw during dependency rebuild.

All notable changes to UMBFY Content Guard will be documented in this file.

## [1.0.0] — 2026-09-05

First public release of **UMBFY.Umbraco.ContentGuard** for Umbraco CMS **17.x** and **18.x**.

### Added

- Where Used — authorized inbound references for content and media
- Safe Delete — Warn / RequireConfirmation / Block with server-side lifecycle enforcement
- Publish Guard — pre-publish dependency validation with confirmation tickets
- Content Health — site-wide integrity dashboard with explicit index states
- Multilingual Validation — culture and language-fallback dependency checks
- Dependency Impact — bounded inbound/outbound impact with risk classification
- Durable dependency index with existing-site first-install bootstrap (no manual re-save)
- Reference coverage: Content Picker, Media, Multi URL Picker internal links, RTE internal links, Block Grid / Block List nested supported editors
- Authorization-aware APIs and UI (restricted relationships influence policy without leaking identity)
- Content Guard realtime invalidation hub for dashboard/workspace refresh (UX only; APIs remain authoritative)
- UMBFY-branded Backoffice experience for Umbraco 17 and 18

### Fixed

- U17/U18 content-state compatibility: publish/culture APIs accessed via `IContentStateAccessor` (no compile-time binding to moved `Published` / `PublishedCultures` members)
- Never-bootstrapped indexes are not reported Healthy; guards fail closed until Ready
- Fresh installs ensure schema, clear install-time index errors, and run initial rebuild
- Entity lookups use U17/U18-safe key APIs (`GetById(Guid)` path)
- Content Picker scanner accepts stored `umb://document/...` UDI strings (existing-site bootstrap)
- Fresh-database safety: index schema Upgrader/bootstrap waits for `IRuntimeState.Level == Run` so pre-install startups never touch `umbracoKeyValue`
- Fresh-install completion: when `UmbracoApplicationStarted` fires during Install, bootstrap waits for `RuntimeLevel.Run` (and also hooks `UnattendedInstallNotification`) so Where Used / Impact are not left permanently stale
- Empty-site rebuild marks `LastSuccessfulIndexUtc` so Where Used does not stay permanently “out of date”
- Content Health Dependency Index recovery card with one-click admin rebuild (background, single-flight)
- Existing-site bootstrap recovers empty “Ready” false positives when the site already has content/media (no node-by-node save/publish)
- Rebuild Index permission includes Umbraco Super user and Settings-section operators (Super is not always in Administrators)
- Dependency enumeration walks content and media from `Constants.System.Root` in batches for complete existing-site coverage

### Known limitations

- Third-party custom editors require dedicated scanner support (not claimed in V1)
- Impact traversal is intentionally bounded (depth/result limits)
- Content Guard SignalR invalidation is process-local unless the host configures SignalR scale-out
