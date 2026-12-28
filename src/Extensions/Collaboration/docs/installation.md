# Installation

Install **UMBFY.Umbraco.Collaboration** from NuGet into an Umbraco CMS **17.x** or **18.x** host.

## Requirements

- Umbraco CMS 17.x or 18.x (NuGet range `[17.0.0,19.0.0)`)
- .NET host matching your Umbraco version (`net10.0` for current ecosystem builds)
- Backoffice users with normal Umbraco login (Collaboration uses `BackOfficeAccess`)
- **No Node.js** required for consumers

Redis is **optional**. Single-node hosts work with defaults.

## Install

```bash
dotnet add package UMBFY.Umbraco.Collaboration
```

Or add a `PackageReference`:

```xml
<PackageReference Include="UMBFY.Umbraco.Collaboration" Version="1.0.2" />
```

The example pins the prior stable version; the V2 preview is not release-certified. Restore and run your Umbraco site as usual. The package registers via Umbraco composers and ships static web assets under `/App_Plugins/UMBFY.Collaboration/`.

## Verify

1. Boot the site and sign in to the backoffice.
2. Confirm a single Collaboration header icon opens Messages, Changes and Team (Team Pulse).
3. Open browser network tools and confirm `/App_Plugins/UMBFY.Collaboration/umbraco-package.json` and `umbfy-collaboration.js` return **200**.
4. Confirm the SignalR hub negotiates at `/umbraco/collaborationHub` for authenticated backoffice sessions.

## Multi-node

For load-balanced hosts, enable Redis. See [redis.md](redis.md) and [multi-node.md](multi-node.md).

## Configuration

See [configuration.md](configuration.md). Defaults are privacy-safe and work without Redis.

## Uninstall

See [uninstall.md](uninstall.md).

For owner-only V2 release validation, see the [packed install and upgrade gate](upgrade.md#packaged-sqlite-upgrade-and-restart-gate-v2-preview).
