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
# Umbraco 18 (default) — SQLite file Umbraco_v18.sqlite.db
.\scripts\Run-ValidationHost.ps1

# Umbraco 17 — SQLite file Umbraco_v17.sqlite.db
.\scripts\Run-ValidationHost.ps1 -Channel 17
```

Equivalent:

```powershell
dotnet restore UMBFY.Umbraco.Ecosystem.sln -p:UmbracoChannel=17
dotnet run --project src/Platform/UMBFY.Umbraco.Web --property:UmbracoChannel=17 --no-restore
```

Set `UMBFY_UMBRACO_CHANNEL` to `17` or `18` so the host loads `appsettings.Umbraco17.json` or `appsettings.Umbraco18.json`. Launch profiles `UMBFY.Umbraco.Web` and `UMBFY.Umbraco.Web (17)` set that variable; F5 on the 17 profile still needs a 17 restore first (`-p:UmbracoChannel=17`). Output is isolated under `bin/<channel>/` and `obj/<channel>/`.

Unattended install credentials must be supplied through user secrets or environment variables; they are not stored in the repository.

## Client builds

npm workspaces:

```json
"src/Shared/Backoffice",
"src/Extensions/*/UMBFY.Umbraco.*/Client"
```

Vite writes extension assets into the Razor Class Library `wwwroot/App_Plugins/<Package>/` folder so `dotnet pack` includes them as static web assets.
