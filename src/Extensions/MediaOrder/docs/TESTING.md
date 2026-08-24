# Media Order testing

## Automated

From the repository root:

```powershell
npm ci
npm run lint
npm run typecheck
npm test
npm run build

dotnet restore UMBFY.Umbraco.Ecosystem.sln
dotnet build UMBFY.Umbraco.Ecosystem.sln -c Release
dotnet test UMBFY.Umbraco.Ecosystem.sln -c Release

.\scripts\Pack-Extension.ps1 -Name MediaOrder
.\scripts\Validate-Package.ps1 -Name MediaOrder
```

## Visual validation (Playwright)

Requires a running Umbraco validation host and backoffice credentials supplied through environment variables:

```powershell
$env:UMBFY_BACKOFFICE_URL = "https://localhost:44300/umbraco"
$env:UMBFY_BACKOFFICE_USER = "<email>"
$env:UMBFY_BACKOFFICE_PASSWORD = "<password>"

npm run test:visual --workspace @umbfy/umbraco-media-order
```

Screenshots are written to `artifacts/visual-validation/MediaOrder`.

## Umbraco version matrix

| Matrix | Host / packages | Coverage |
| --- | --- | --- |
| Umbraco 18.x | `UMBFY.Umbraco.Web` validation host (`18.1.1`, default `-p:UmbracoChannel=18`) | Boot, unit, integration, pack, Playwright |
| Umbraco 17.x | Same host retargeted with `-p:UmbracoChannel=17` (`17.6.2`) plus package range `[17.0.0,19.0.0)` and `@umbraco-cms/backoffice@17.6.2` | Restore+run 17 host, compile, client tests, nuspec range validation |

Run the Umbraco 17 compile check:

```powershell
dotnet test src/Extensions/MediaOrder/tests/UMBFY.Umbraco.MediaOrder.Umbraco17.Tests/UMBFY.Umbraco.MediaOrder.Umbraco17.Tests.csproj -c Release
```

Run the 17 validation host (fresh SQLite at `umbraco/Data/v17/Umbraco.sqlite.db`, not the v18 database):

```powershell
.\scripts\Run-ValidationHost.ps1 -Channel 17
```

## Manual acceptance checklist

Exercise the Media library with the sort control visible:

1. Default shows **Upload Date ↓** so newest media appears first
2. Change to **Name ↑/↓**, **Upload Date ↑/↓**, **File Size ↑/↓**
3. Upload one or more images — they appear at the beginning of the listing (Upload Date descending)
4. Confirm pagination resets to page 1 on sort change
5. Confirm search, folders, selection, bulk actions, list/grid, and Create still work
