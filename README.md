# UMBFY.Umbraco.Ecosystem

One repository for development and ecosystem validation; independently installable NuGet and Umbraco Marketplace packages for distribution.

This monorepo contains:

- `UMBFY.Umbraco.Web` — the real Umbraco 18 validation host (packages still install on Umbraco 17)
- `UMBFY.Umbraco.Core` — host-only business logic
- `UMBFY.Umbraco.Shared` — small shared .NET helpers
- `@umbfy/umbraco-shared-backoffice` — small shared Lit/TypeScript helpers
- Independently packable extensions under `src/Extensions`

There is no ecosystem NuGet package. Each extension publishes on its own.

## Requirements

- .NET SDK 10 (see `global.json`)
- Node.js 22+
- PowerShell 7+

## Quick start

```powershell
npm ci
npm run build
dotnet restore
dotnet build UMBFY.Umbraco.Ecosystem.sln -c Release
dotnet test UMBFY.Umbraco.Ecosystem.sln -c Release
dotnet run --project src/Platform/UMBFY.Umbraco.Web
```

Unattended install credentials belong in .NET user secrets, not in source:

```powershell
dotnet user-secrets set "Umbraco:CMS:Unattended:InstallUnattended" "true" --project src/Platform/UMBFY.Umbraco.Web
dotnet user-secrets set "Umbraco:CMS:Unattended:UnattendedUserName" "Administrator" --project src/Platform/UMBFY.Umbraco.Web
dotnet user-secrets set "Umbraco:CMS:Unattended:UnattendedUserEmail" "admin@local.test" --project src/Platform/UMBFY.Umbraco.Web
dotnet user-secrets set "Umbraco:CMS:Unattended:UnattendedUserPassword" "<local-only-password>" --project src/Platform/UMBFY.Umbraco.Web
```

## Packages

| Package | Marketplace title | Path |
| --- | --- | --- |
| `UMBFY.Umbraco.MediaOrder` | Media Order for Umbraco | `src/Extensions/MediaOrder` |

```powershell
.\scripts\Pack-Extension.ps1 -Name MediaOrder
.\scripts\Validate-Package.ps1 -Name MediaOrder
```

Do not publish from feature branches. Public NuGet and Marketplace publishing originates from `main` / release tags.

## Layout

```text
src/Platform     Validation host and host-only logic
src/Shared       Shared .NET and backoffice helpers
src/Extensions   Independently packable Umbraco packages
tests            Architecture, integration, and host tests
scripts          Ecosystem build, test, pack, and scaffold tools
```

See `docs/architecture/ARCHITECTURE.md` and `CONTRIBUTING.md`.
