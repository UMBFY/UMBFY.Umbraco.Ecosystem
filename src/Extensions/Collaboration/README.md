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

## COL-00 status

This release establishes the dual-version package foundation only. Realtime collaboration behaviour arrives in later milestones (COL-01+).

The backoffice shows a minimal **Collaboration** header app to prove package assets load end-to-end.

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
