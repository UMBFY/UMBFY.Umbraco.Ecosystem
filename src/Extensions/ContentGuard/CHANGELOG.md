# Changelog


## Unreleased

### Changed

- **Every feature works without a licence on development hosts** (`localhost`, loopback, `*.localhost`, `*.local`,
  `*.test`), as the Hub says and as the Starter Kit and Content Studio do. Publish Guard and a Safe Delete mode set to
  confirm or block now also apply there. Live sites need a licence as before.

- **Content Health stands under UMBFY › Content Guard** instead of as a tab in Content (Hub 1.1.0 or newer). Old links lead
  there. People who may open Content but have no UMBFY item in the top bar keep the tab.

- Content Health, Where Used and Impact no longer show the UMBFY logo, "UMBFY Content Guard" and "Powered by UMBFY".

### Fixed

- **The first start no longer hangs now and then on SQLite.** The index tables are created while the site is already
  running. If another package wrote at that moment, the set-up waited for minutes and the index stayed empty. It now
  takes the lock before it reads.
- **A fresh install no longer has its first publish cancelled as `IndexUnhealthy`.** The dependency index is built
  in the background once Umbraco reaches `RuntimeLevel.Run`, so a publish arriving before that build — which on a new
  site is exactly when a package or an editor publishes the first page — met an index that had never been built and
  was refused, with nothing an editor could do about it. Publish Guard now initialises an index that has never been
  built and waits up to `UMBFY:ContentGuard:PublishGuard:IndexInitializationWaitSeconds` (default 60, `0` restores
  the immediate decision) before deciding, then judges on real dependency data. This is an ordering fix, not a
  bypass: an index with a recorded error is never rebuilt by the guard, and a rebuild that does not finish in time
  still refuses the publish.

### Security

- **Removing the Hub package no longer unlocks the paid features.** The standalone licence
  fallback reported `Active` / usable when `IUmbfyLicenseContext` was absent, so a site with
  Hub uninstalled was treated as fully licensed. Standalone is now **Free**: `IsUsable` is
  false and the edition is `Free`. Free features are unaffected.

### Added

- **Capability-based entitlements** (`ContentGuardCapabilities`, `ContentGuardEntitlementPolicy`),
  the same shape as Environment Manager's. Features ask for a capability, never an edition, so
  the commercial matrix can change without touching feature code.

  | Edition | Includes |
  | --- | --- |
  | **Free** | Where Used; Safe Delete in **Warn** mode |
  | **Professional** | + Safe Delete RequireConfirmation/Block, Publish Guard, Content Health, Impact |
  | **Agency** | + multilingual validation, custom reference providers, reporting |
  | **Enterprise** | Agency (no Enterprise-only capability today) |

  An unknown or missing edition resolves to Free — a licence is never invented.

- `IContentGuardEffectivePolicy`: one choke point that resolves what the configured policy
  actually does on this installation.

### Changed

- **Licensing downgrades; it never blocks.** Unlicensed, a configured Safe Delete
  `Block`/`RequireConfirmation` degrades to `Warn` and Publish Guard stands down, so publishing
  and deleting still work — refusing a content operation to enforce a licence would break the
  customer's site (REVIEW.md R-BEH-2, R-BEH-3, R-DATA-5). A licence context that throws is
  treated as Free rather than propagating.
- **Content Health and Impact now require Professional.** They answer `403` with the capability,
  the edition and a manage-subscription link, and the backoffice shows an upgrade notice instead
  of "unable to load" — a licensing boundary is not a failure.
- **Index rebuild is no longer licence-gated.** The dependency index powers Where Used, which is
  free, so a site must always be able to rebuild it. It remains restricted to administrators.
  (Previously the only enforced boundary, and it gated the wrong thing.)

- **Real pagination on every list.** Where Used, Content Health and Impact had their own hand-rolled
  Previous/Next buttons — three copies of the same page arithmetic, each with its own `PAGE_SIZE` and its own
  translation keys. They now share one `umbfy-list-pager` footer built on the shared UMBFY paging model
  (`@umbfy/umbraco-shared-backoffice`): page numbers via Umbraco's own `uui-pagination`, an item range
  ("Showing 1–25 of 312"), a **Per page** choice of 25 / 50 / 100, controls disabled while a request is in
  flight, and a labelled navigation region with a live region announcing the page. Paging keys are now shared
  (`paging_*`); the duplicated `whereUsed_previous` / `whereUsed_next` / `whereUsed_pageStatus` and
  `impact_previous` / `impact_next` / `impact_pageStatus` keys are gone.
- A page left behind by a shrinking result set (a filter narrowed, a rebuild finished, a realtime
  invalidation) now falls back to the last page that exists instead of showing an empty list with a dead
  Previous button.

- **Installs the UMBFY Hub:** the package now depends on `UMBFY.Umbraco.Hub` (`[1.0.0,2.0.0)`), so the UMBFY section, "Connect UMBFY Account", licences and update checks come with it. Nothing contacts the UMBFY portal until the site is connected.

## [1.0.2] — 2026-11-03

### Fixed
- Standalone installs without Hub no longer fail DI boot (`IUmbfyLicenseContext` missing while activating `ContentGuardLicenseGate`).
- Without Hub, Content Guard runs in standalone usable mode so index rebuild / core features remain available; when Hub is installed its license context is still preferred.

## [1.0.1] — 2026-11-02

### Fixed
- Multi URL Picker `unique: null` / wrong JSON token kinds no longer throw (`InvalidOperationException` on `JsonValueKind.Null`) during dependency scanning or rebuild.
- Rich Text TipTap attrs with null/`wrong-type` GUID fields (`unique`, `mediaKey`, …) no longer throw via `JsonElement.TryGetGuid`.
- Media Picker null/`wrong-type` `mediaKey` entries are skipped safely; valid siblings are retained.
- Dependency-index save handlers retry once on failure and never cancel Umbraco save/publish when indexing fails.
- Publish Guard lifecycle evaluation catches unexpected exceptions and fails closed without escaping the notification handler.

### Added
- Universal property reference provider architecture (contracts, registry, resolver, generic JSON/UDI fallback) — carried from develop unreleased.
- Public `AddContentGuardReferenceProvider<T>()` registration for custom/third-party editors.
- Developer docs: `docs/CUSTOM-PROPERTY-EDITOR-REFERENCES.md`.
- Publishing reliability regression tests (null GUID scanners, index isolation, Publish Guard allow/block/bulk/scheduled paths).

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
