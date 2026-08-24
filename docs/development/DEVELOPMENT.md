# Development

One repository for development and ecosystem validation; independently installable NuGet and Umbraco Marketplace packages for distribution.

## Baseline

- Public packages: Umbraco CMS **17.x and 18.x** (`[17.0.0,19.0.0)`)
- Validation host: Umbraco CMS **18.1.1**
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
.\scripts\Pack-Extension.ps1 -Name MediaOrder
.\scripts\Validate-Package.ps1 -Name MediaOrder
```

## Validation host

Run `src/Platform/UMBFY.Umbraco.Web`. SQLite is configured for Development. Unattended install credentials must be supplied through user secrets or environment variables; they are not stored in the repository.

## Client builds

npm workspaces:

```json
"src/Shared/Backoffice",
"src/Extensions/*/UMBFY.Umbraco.*/Client"
```

Vite writes extension assets into the Razor Class Library `wwwroot/App_Plugins/<Package>/` folder so `dotnet pack` includes them as static web assets.
