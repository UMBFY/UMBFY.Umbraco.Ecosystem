# Development

One repository for development and ecosystem validation; independently installable NuGet and Umbraco Marketplace packages for distribution.

## Baseline

- Public packages: Umbraco CMS **17.x and 18.x** (`[17.0.0,19.0.0)`)
- Validation host: Umbraco CMS **18.1.1** by default (`-p:UmbracoChannel=17` retargets to **17.6.2**)
- Target framework **net10.0**
- Central package versions in `Directory.Packages.props`
- Node.js 22+ for backoffice clients

## Commands

```powershell
npm ci
npm run build
npm run lint
npm run check
npm test

dotnet restore
dotnet build UMBFY.Umbraco.Ecosystem.sln -c Release
dotnet test UMBFY.Umbraco.Ecosystem.sln -c Release

.\scripts\Build-Ecosystem.ps1
.\scripts\Test-Ecosystem.ps1
.\scripts\Run-ValidationHost.ps1
.\scripts\Run-ValidationHost.ps1 -Channel 17
.\scripts\Pack-Extension.ps1 -Name MediaOrder
.\scripts\Validate-Package.ps1 -Name MediaOrder
```

## Validation host

`UMBFY.Umbraco.Web` is a single host. Switch Umbraco 17 vs 18 at restore/build time (packages are compile-time). Do not mix a restore from one channel with a build from the other.

```powershell
# Umbraco 18 (default) — existing SQLite file Umbraco_v18.sqlite.db
.\scripts\Run-ValidationHost.ps1

# Umbraco 17 — new empty database at umbraco/Data/v17/Umbraco.sqlite.db
# (never reuse or copy the v18 database; 17 cannot migrate an 18 schema)
.\scripts\Run-ValidationHost.ps1 -Channel 17
```

Equivalent:

```powershell
dotnet restore UMBFY.Umbraco.Ecosystem.sln -p:UmbracoChannel=17
dotnet run --project src/Platform/UMBFY.Umbraco.Web --property:UmbracoChannel=17 --launch-profile "UMBFY.Umbraco.Web (17)" --no-restore
```

Do not use `dotnet run -p:UmbracoChannel=17` from the Web project folder: `-p` is `--project`, and the default launch profile is 18. Use `--property:UmbracoChannel=17` and the 17 launch profile, or `.\scripts\Run-ValidationHost.ps1 -Channel 17`.

The host creates `umbraco/Data/v17/` if it is missing (SQLite cannot create that folder itself). First v17 boot is a **new install** (unattended if user secrets are set). Do not copy `Umbraco_v18.sqlite.db`. If a previous v17 attempt left a half-migrated file, delete `src/Platform/UMBFY.Umbraco.Web/umbraco/Data/v17/` and run again.

Unattended install credentials must be supplied through user secrets or environment variables; they are not stored in the repository.

## Client builds

npm workspaces:

```json
"src/Shared/Backoffice",
"src/Extensions/*/UMBFY.Umbraco.*/Client"
```

Vite writes extension assets into the Razor Class Library `wwwroot/App_Plugins/<Package>/` folder so `dotnet pack` includes them as static web assets.
