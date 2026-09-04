# Changelog

All notable changes to UMBFY Content Guard will be documented in this file.

## [0.1.0] — Unreleased

### Added

- Content Guard realtime invalidation via dedicated `ContentGuardHub` (coarse events only). Where Used, Impact, Content Health, and open guard modals auto-refresh after index mutations/rebuild; reconnect triggers one refresh. Multi-node SignalR scale-out is not configured in this package (document limitation).
- CG-00: Package foundation — project structure, composer, backoffice entry point, configuration, and test scaffolding.
- CG-01: Content Dependency Engine — scanner-based dependency discovery with built-in scanners for Content Picker, Multi-Node Tree Picker, Media Picker, Block List, Block Grid, and Rich Text (structured JSON only). Bounded traversal with configurable depth/element/result limits. Deterministic deduplication. Culture-aware scanning. Extensible via custom `IContentDependencyScanner` registration.
- CG-02: Dependency Index — durable NPoco projection of CG-01 edges (`umbfyContentGuardDependency` + meta table), source replacement semantics, reverse lookup by target key, rebuild with batching/cancellation/failure isolation, ContentSaved/MediaSaved lifecycle integration, source delete/recycle outbound cleanup, inbound edges retained on target removal for future broken-reference detection.
- CG-03: Where Used — authorized reverse lookup of inbound references via the CG-02 index (no content-tree scan), permission-filtered Management API, paginated/deterministically ordered results with culture/segment/path/state context, and document/media workspace views in the backoffice.
- CG-04: Safe Delete Guard — shared policy evaluator, auth-aware impact query over the CG-02 index, server-side Content/Media delete & recycle-bin cancellation, fingerprint-bound confirmation tickets, Management API evaluate/confirm endpoints, and backoffice trash modal UX that reuses Where Used presentation.
- CG-05: Publish Guard — reusable dependency target-state/finding evaluation (for CG-06 reuse), Publish Guard policy/config independent of Safe Delete, server-side `ContentPublishingNotification` / `ContentSendingToPublishNotification` cancellation, finding+state fingerprint confirmation, Management API evaluate/confirm endpoints, and backoffice publish / save-and-publish UX.
- CG-06: Content Health — authorization-aware read model over CG-02 edges + CG-05 findings, paged/filterable Management API, visible-only summaries with restricted-findings indicator, explicit index unhealthy/rebuilding/unavailable states, and Content Guard dashboard UX.
- CG-07: Multilingual Validation — culture/variant dependency checks via `IDependencyCultureValidator`, Umbraco language `FallbackIsoCode` support, new finding codes (`TargetCultureMissing`, `TargetCultureUnpublished`, `CultureFallbackUnavailable`, `CultureStateUnresolvable`), Publish Guard + Content Health integration, independently disableable config.
- CG-08: Dependency Intelligence — authorization-aware inbound/outbound impact projection over CG-02 with bounded depth-2 traversal, CG-05/CG-07 finding enrichment, deterministic risk classification, paged Management API, and document/media Impact workspace views.
- CG-09: Product Hardening — rebuild resilience (cancel/partial-fail/interrupted restart, serialized rebuilds, sanitized diagnostics), request-scoped auth caching, Publish Guard culture input bounds, confirmation/API-limit/config/performance hardening tests, and production documentation.

### Changed

- Package README, NuGet metadata, and `umbraco-marketplace.json` updated for nuget.org and Umbraco Marketplace listing copy.

### Fixed

- Fresh installs no longer report Dependency Index as Unavailable or block Publish Guard when index tables were missing or never rebuilt. Schema is ensured at runtime, install-time index errors are cleared, and an initial rebuild runs after startup.
- Where Used / Publish Guard no longer call `IContentService.GetByIds(IEnumerable<Guid>)`, which was removed from that interface in Umbraco 18 (moved to `IPublishableContentService`). Lookups now use `IContentServiceBase.GetById(Guid)`, which exists on both Umbraco 17 and 18.
- CG-10: Where Used no longer binds `IContent.Published` / `IContent.PublishedCultures` (U17) or the U18 `IPublishableContentBase` equivalents at compile time. Publish and culture state go through `IContentStateAccessor` with runtime interface-graph binding so one `[17,19)` binary works on both majors. Never-bootstrapped indexes are no longer reported Healthy.
