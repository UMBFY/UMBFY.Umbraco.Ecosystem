# NuGet

Each extension packs independently. There is no ecosystem metapackage.

## Pack locally

```powershell
.\scripts\Pack-Extension.ps1 -Name MediaOrder
.\scripts\Pack-Extension.ps1 -Name MediaOrder -Version 0.1.0
```

Output:

```text
artifacts/packages/<Extension>/UMBFY.Umbraco.<Extension>.<version>.nupkg
```

The script builds the Vite client, builds Release, runs the extension unit tests, packs, and prints the package path.

Validate:

```powershell
.\scripts\Validate-Package.ps1 -Name MediaOrder
```

Manual equivalent:

```powershell
dotnet pack src/Extensions/MediaOrder/UMBFY.Umbraco.MediaOrder/UMBFY.Umbraco.MediaOrder.csproj -c Release -p:Version=0.1.0
```

## Publish to nuget.org

### CI (preferred)

Push a package-scoped tag from `main`:

```text
MediaOrder/v0.1.0
```

Workflow: `.github/workflows/release-package.yml`  
Guide: [RELEASING.md](RELEASING.md)

Required secret: `NUGET_API_KEY`.

### Local (optional)

```powershell
$env:NUGET_API_KEY = '<your-key>'
.\scripts\Publish-Extension.ps1 -Name MediaOrder -Version 0.1.0
```

## Package contract

- Consumers install the nupkg into Umbraco 17 or 18 sites and do **not** need Node.js.
- Nuspec dependencies are `[17.0.0,19.0.0)` for `Umbraco.Cms.Core`, `Umbraco.Cms.Web.Common`, and `Umbraco.Cms.Infrastructure`.
- Marketplace listings use `VersionDependencyMode: SemVer` so that range is honoured.
