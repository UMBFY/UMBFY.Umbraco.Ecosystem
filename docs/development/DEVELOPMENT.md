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

# Umbraco 17 — new SQLite file Umbraco_v17.sqlite.db (never the v18 file)
.\scripts\Run-ValidationHost.ps1 -Channel 17
```

Equivalent:

```powershell
dotnet restore UMBFY.Umbraco.Ecosystem.sln -p:UmbracoChannel=17
dotnet run --project src/Platform/UMBFY.Umbraco.Web --property:UmbracoChannel=17 --launch-profile "UMBFY.Umbraco.Web (17)" --no-restore
```

Do not use `dotnet run -p:UmbracoChannel=17` from the Web project folder: `-p` is `--project`, and the default launch profile is 18. Use `--property:UmbracoChannel=17` and the 17 launch profile, or `.\scripts\Run-ValidationHost.ps1 -Channel 17`.

### First-time Umbraco 17 install (recommended)

Use **unattended install** with a pre-set SQLite connection string. Do **not** clear the connection string in the installer UI — an empty string fails with “Database configuration is invalid”.

```powershell
# from repo root
dotnet user-secrets set "Umbraco:CMS:Unattended:InstallUnattended" "true" --project src/Platform/UMBFY.Umbraco.Web
dotnet user-secrets set "Umbraco:CMS:Unattended:UnattendedUserName" "Administrator" --project src/Platform/UMBFY.Umbraco.Web
dotnet user-secrets set "Umbraco:CMS:Unattended:UnattendedUserEmail" "admin@local.test" --project src/Platform/UMBFY.Umbraco.Web
dotnet user-secrets set "Umbraco:CMS:Unattended:UnattendedUserPassword" "<local-only-password>" --project src/Platform/UMBFY.Umbraco.Web

# clear any failed installer / half-created v17 DB (v18 file is left alone)
Remove-Item -Force src\Platform\UMBFY.Umbraco.Web\umbraco\Data\Umbraco_v17.sqlite.db* -ErrorAction SilentlyContinue
Remove-Item -Recurse -Force src\Platform\UMBFY.Umbraco.Web\umbraco\Data\TEMP -ErrorAction SilentlyContinue
Remove-Item -Recurse -Force src\Platform\UMBFY.Umbraco.Web\umbraco\Data\v17 -ErrorAction SilentlyContinue

.\scripts\Run-ValidationHost.ps1 -Channel 17
```

v17 uses `|DataDirectory|/Umbraco_v17.sqlite.db` with `InstallMissingDatabase: true`. Do not copy `Umbraco_v18.sqlite.db`.

Connection strings live only in `appsettings.Umbraco17.json` / `appsettings.Umbraco18.json`. The Umbraco installer may still write into `appsettings.json` during a manual install — that is ignored on the next boot (channel DSN is forced last). Revert any installer-written `ConnectionStrings` in `appsettings.json` / `appsettings.Development.json` before committing. Prefer unattended install so you never open the database wizard.

## Client builds

npm workspaces:

```json
"src/Shared/Backoffice",
"src/Extensions/*/UMBFY.Umbraco.*/Client"
```

Vite writes extension assets into the Razor Class Library `wwwroot/App_Plugins/<Package>/` folder so `dotnet pack` includes them as static web assets.
