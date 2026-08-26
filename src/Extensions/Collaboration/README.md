# UMBFY Collaboration for Umbraco

Real-time presence, editing awareness and conflict prevention for Umbraco teams.

## Supported Umbraco versions

- Umbraco CMS **17.x**
- Umbraco CMS **18.x**

NuGet dependency range: `[17.0.0,19.0.0)`.

## Install

```bash
dotnet add package UMBFY.Umbraco.Collaboration
```

Consumers do not need Node.js.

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

Uses `InMemoryPresenceStore` and local SignalR (no Redis).

### Multi-node / load-balanced

```json
{
  "ConnectionStrings": {
    "UMBFY.Collaboration": "localhost:6379"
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

Or set `Distributed:ConnectionString` directly (do not commit secrets). Enables `RedisPresenceStore` and the SignalR Redis backplane. Sticky sessions are optional when the backplane is enabled.

### Privacy (COL-09)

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

These switches never bypass Umbraco content/media permissions. Display names never fall back to email.

## COL-01 status

Authenticated realtime transport is available at `/umbraco/collaborationHub`.
Presence semantics arrive in COL-02.

The backoffice header app shows transport status:
`Disconnected` / `Connecting` / `Connected` / `Reconnecting`.

## Development

Client assets are built into the RCL `wwwroot` folder (served as `/App_Plugins/UMBFY.Collaboration/`).

```powershell
npm ci
npm run build --workspace @umbfy/umbraco-collaboration

dotnet build src/Extensions/Collaboration/UMBFY.Umbraco.Collaboration/UMBFY.Umbraco.Collaboration.csproj -c Release
dotnet pack src/Extensions/Collaboration/UMBFY.Umbraco.Collaboration/UMBFY.Umbraco.Collaboration.csproj -c Release
```

Or:

```powershell
.\scripts\Pack-Extension.ps1 -Name Collaboration
.\scripts\Validate-Package.ps1 -Name Collaboration
```

## Documentation

- Roadmap: [docs/ROADMAP.md](docs/ROADMAP.md)
- Architecture: [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md)
- Testing: [docs/TESTING.md](docs/TESTING.md)

## Identity

| | |
| --- | --- |
| NuGet | `UMBFY.Umbraco.Collaboration` |
| Alias prefix | `UMBFY.Collaboration.` |
| npm workspace | `@umbfy/umbraco-collaboration` |
| Static assets | `/App_Plugins/UMBFY.Collaboration/` |
