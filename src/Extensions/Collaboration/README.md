# UMBFY Collaboration for Umbraco

Real-time presence, editing awareness, change notifications, and conflict prevention for Umbraco teams.

Publisher: **UMBFY** · NuGet: `UMBFY.Umbraco.Collaboration` · License: MIT

## Supported Umbraco versions

- Umbraco CMS **17.x**
- Umbraco CMS **18.x**

NuGet dependency range: `[17.0.0,19.0.0)`.

## Install

```bash
dotnet add package UMBFY.Umbraco.Collaboration
```

Consumers do not need Node.js. See [docs/installation.md](docs/installation.md).

## Configuration

### Single-node / local development (default)

```json
{
  "UMBFY": {
    "Collaboration": {
      "Distributed": {
        "Enabled": false
      }
    }
  }
}
```

Uses in-memory presence and local SignalR (no Redis). Full reference: [docs/configuration.md](docs/configuration.md).

### Multi-node / load-balanced

```json
{
  "ConnectionStrings": {
    "UMBFY.Collaboration": "YOUR_REDIS_CONNECTION"
  },
  "UMBFY": {
    "Collaboration": {
      "Distributed": {
        "Enabled": true,
        "ConnectionStringName": "UMBFY.Collaboration",
        "KeyPrefix": "umbfy:collaboration:"
      }
    }
  }
}
```

Do not commit secrets. Details: [docs/redis.md](docs/redis.md), [docs/multi-node.md](docs/multi-node.md).

### Privacy

```json
{
  "UMBFY": {
    "Collaboration": {
      "Privacy": {
        "ShowResourceNames": true,
        "ShowEditingState": true
      }
    }
  }
}
```

These switches never bypass Umbraco permissions. Display names never fall back to email. See [docs/privacy-security.md](docs/privacy-security.md).

## User guide

Editors: [docs/user-guide.md](docs/user-guide.md) (online users, resource awareness, editing indicators, notifications, multi-tab, reconnect, privacy, what is not retained).

## Documentation

| Doc | Audience |
| --- | --- |
| [Installation](docs/installation.md) | Admins |
| [Configuration](docs/configuration.md) | Admins |
| [User guide](docs/user-guide.md) | Editors |
| [Redis](docs/redis.md) | Admins |
| [Multi-node](docs/multi-node.md) | Admins |
| [Privacy & security](docs/privacy-security.md) | Admins / security |
| [Troubleshooting](docs/troubleshooting.md) | Admins |
| [Compatibility](docs/compatibility.md) | Admins |
| [Upgrade](docs/upgrade.md) | Admins |
| [Uninstall](docs/uninstall.md) | Admins |
| [Rollback](docs/rollback.md) | Admins |
| [Support](docs/support.md) | Everyone — bugs, suggestions, compatibility |
| [Release notes 1.0.0-rc.1](docs/RELEASE-NOTES-v1.0.0-rc.1.md) | Everyone |
| [Release notes 0.1.0](docs/RELEASE-NOTES-v0.1.0.md) | Everyone |
| [Changelog](CHANGELOG.md) | Everyone |
| [Architecture](docs/ARCHITECTURE.md) | Contributors |
| [Testing](docs/TESTING.md) | Contributors |
| [Production acceptance](docs/PRODUCTION-ACCEPTANCE.md) | Contributors / release |
| [Roadmap](docs/ROADMAP.md) | Contributors |

## Support / Feedback

Bugs, compatibility reports, and feature suggestions:

- [UMBFY-Packages issues](https://github.com/UMBFY/UMBFY-Packages/issues)

See [docs/support.md](docs/support.md) for templates and what to include.

## Development (contributors)

```powershell
npm ci
npm run build --workspace @umbfy/umbraco-collaboration

dotnet build src/Extensions/Collaboration/UMBFY.Umbraco.Collaboration/UMBFY.Umbraco.Collaboration.csproj -c Release
.\scripts\Pack-Extension.ps1 -Name Collaboration
.\scripts\Validate-Collaboration-Distribution.ps1 -SkipPack
```

## Identity

| | |
| --- | --- |
| NuGet | `UMBFY.Umbraco.Collaboration` |
| Publisher | UMBFY |
| Alias prefix | `UMBFY.Collaboration.` |
| npm workspace | `@umbfy/umbraco-collaboration` |
| Static assets | `/App_Plugins/UMBFY.Collaboration/` |
| Hub | `/umbraco/collaborationHub` |
