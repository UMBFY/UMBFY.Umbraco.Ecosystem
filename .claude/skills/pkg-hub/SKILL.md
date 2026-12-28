---
name: pkg-hub
description: Working on UMBFY.Umbraco.Hub (src/Extensions/Hub): the UMBFY backoffice section, package registry UI, Connect UMBFY Account, portal registration/heartbeat/sync, cached licences, update checks, diagnostics, feedback, ratings and support. Use for any Hub change or when a package needs a new Hub-provided capability.
---

# UMBFY Hub (ADR-0005)

**Role:** the shell every package installs (NuGet dependency `[1.0.0,2.0.0)`). Packages never use Hub types; they
register through Shared contracts and the Hub discovers them at runtime.

## Where things are (`src/Extensions/Hub/UMBFY.Umbraco.Hub/`)

| Area | Files |
| --- | --- |
| DI and defaults | `Composers/HubComposer.cs` (`TryAdd*`, so packages' fallbacks are replaced, not duplicated) |
| Backoffice API | `Api/HubController.cs`, `Api/HubSupportController.cs` (route `umbfy/hub`) |
| Platform link | `Ecosystem/HttpUmbfyEcosystemClient.cs` (connected), `LocalUmbfyEcosystemClient.cs` (not connected: sends nothing) |
| Background | `UmbfyEcosystemRegistrationHostedService`, `UmbfyEcosystemHeartbeatHostedService`, `UmbfyEcosystemSyncHostedService` |
| Licences | `Ecosystem/CachedUmbfyLicenseContext.cs` (portal licences + offline cache; replaces package fallbacks) |
| Updates | `Ecosystem/CachedUmbfyPackageUpdateService.cs` |
| Access | `Configuration/HubAccessEvaluator.cs`; Administrators get the UMBFY section on first start |
| Local data | `Persistence/` JSON/file stores under `UmbfyHubDataPaths` (feedback, ratings, attachments) |
| Diagnostics | `Services/UmbfyDiagnosticsAggregator.cs` (sanitised via Shared `UmbfyDiagnosticsSanitizer`) |

## Invariants

- Works fully offline / unconnected; nothing leaves the site until "Connect UMBFY Account".
- Never hard-codes sibling package names; everything comes from `IUmbfyPackageRegistry`.
- Hub 1.x stays compatible with packages 1.x: additive changes only. A breaking Shared contract or Hub shell change is
  a major version for Hub **and** Shared, coordinated across every package.
- Secrets/tokens from the platform are never returned to the browser or logged.
- Hub runs on every node; background sync must tolerate load-balanced sites (idempotent, cached).

## Tests and docs

- `src/Extensions/Hub/tests/UMBFY.Umbraco.Hub.Tests` (fake/stub `IUmbfyEcosystemClient` patterns:
  `StubEcosystemClient`, `CachedUmbfyLicenseContextTests`, `CachedUmbfyPackageUpdateServiceTests`)
- `tests/UMBFY.Umbraco.Hub.Ecosystem.Tests` (Hub ↔ platform contract)
- `src/Extensions/Hub/README.md`, `CHANGELOG.md`; release gate docs in `docs/release/HUB-V1-*.md`

## Changing the Hub ↔ platform contract

Change `IUmbfyEcosystemClient` (Shared) + `HttpUmbfyEcosystemClient` (Hub) + `/api/ecosystem/v1` endpoint (platform,
`ecosystem-platform` skill) in one PR, keep old fields readable, and add a Hub.Ecosystem contract test.
