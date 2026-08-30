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

### Database connection strings

Connection strings are **configurable per channel**. If none is supplied, the host falls back to built-in SQLite files (`Umbraco_v17.sqlite.db` / `Umbraco_v18.sqlite.db`).

Configure in any of these (later sources win):

1. **`appsettings.Umbraco17.local.json`** / **`appsettings.Umbraco18.local.json`** (gitignored — recommended for local SQL Server)
2. **User secrets**
3. **Environment variables**

Copy the example for Umbraco 17 SQL Server:

```powershell
Copy-Item src\Platform\UMBFY.Umbraco.Web\appsettings.Umbraco17.local.json.example `
  src\Platform\UMBFY.Umbraco.Web\appsettings.Umbraco17.local.json
# edit Server/Database/User Id/Password
```

Or use user secrets:

```powershell
dotnet user-secrets set "ConnectionStrings:umbracoDbDSN" "Server=...;Database=...;..." --project src/Platform/UMBFY.Umbraco.Web
dotnet user-secrets set "ConnectionStrings:umbracoDbDSN_ProviderName" "Microsoft.Data.SqlClient" --project src/Platform/UMBFY.Umbraco.Web
dotnet user-secrets set "Umbraco:CMS:Global:InstallMissingDatabase" "false" --project src/Platform/UMBFY.Umbraco.Web
```

For an **existing SQL Server database**, set `InstallMissingDatabase` to `false` so Umbraco does not attempt to create a new database.

On boot:

- SQLite: `[UMBFY] Umbraco 17 → Umbraco_v17.sqlite.db`
- SQL Server: `[UMBFY] Umbraco 17 → configured database (Microsoft.Data.SqlClient)`

### First-time Umbraco 17 install (SQLite)

If you are **not** using your own SQL Server database, use unattended install with SQLite defaults. Do **not** use the database wizard and do **not** run `dotnet run -p:UmbracoChannel=17` (`-p` means `--project`).

```powershell
# from repo root
dotnet user-secrets set "Umbraco:CMS:Unattended:InstallUnattended" "true" --project src/Platform/UMBFY.Umbraco.Web
dotnet user-secrets set "Umbraco:CMS:Unattended:UnattendedUserName" "Administrator" --project src/Platform/UMBFY.Umbraco.Web
dotnet user-secrets set "Umbraco:CMS:Unattended:UnattendedUserEmail" "admin@local.test" --project src/Platform/UMBFY.Umbraco.Web
dotnet user-secrets set "Umbraco:CMS:Unattended:UnattendedUserPassword" "<local-only-password>" --project src/Platform/UMBFY.Umbraco.Web

# clear any failed installer / half-created v17 DB (v18 file is left alone)
Remove-Item -Force src\Platform\UMBFY.Umbraco.Web\umbraco\Data\Umbraco_v17.sqlite.db* -ErrorAction SilentlyContinue
Remove-Item -Recurse -Force src\Platform\UMBFY.Umbraco.Web\umbraco\Data\TEMP -ErrorAction SilentlyContinue

# always use the script (restore + correct launch profile)
.\scripts\Run-ValidationHost.ps1 -Channel 17
```

On boot you should see: `[UMBFY] Umbraco 17 → Umbraco_v17.sqlite.db` (or `configured database` when using SQL Server).

If `appsettings.json` still has installer-written `ConnectionStrings`, delete that section (or `git checkout --` those files). Prefer channel-specific `*.local.json` or user secrets instead.

## Client builds

npm workspaces:

```json
"src/Shared/Backoffice",
"src/Extensions/*/UMBFY.Umbraco.*/Client"
```

Vite writes extension assets into the Razor Class Library `wwwroot/App_Plugins/<Package>/` folder so `dotnet pack` includes them as static web assets.
