# NuGet

Each extension packs independently. There is no ecosystem metapackage.

```powershell
.\scripts\Pack-Extension.ps1 -Name MediaOrder
```

Output:

```text
artifacts/packages/<Extension>/UMBFY.Umbraco.<Extension>.<version>.nupkg
```

The script builds the Vite client, builds Release, runs the extension tests, packs, and prints the package path.

Manual equivalent:

```powershell
dotnet pack src/Extensions/MediaOrder/UMBFY.Umbraco.MediaOrder/UMBFY.Umbraco.MediaOrder.csproj -c Release
```

Publishing to nuget.org is not enabled in this repository yet. When it is, packages will only be published from `main` / release tags.

Consumers install the nupkg into Umbraco 17 or Umbraco 18 sites and do not need Node.js.

Nuspec dependencies are `[17.0.0,19.0.0)` for `Umbraco.Cms.Core` and `Umbraco.Cms.Web.Common`. Marketplace listings use `VersionDependencyMode: SemVer` so that range is honoured.
