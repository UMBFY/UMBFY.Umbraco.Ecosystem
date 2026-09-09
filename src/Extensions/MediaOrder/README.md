# Media Order for Umbraco

Adds **Upload Date (newest first by default)**, **Name**, and **File Size** sorting to the native Umbraco Media library using server-side collection ordering.

## Supported Umbraco versions

- Umbraco CMS **17.x**
- Umbraco CMS **18.x**

NuGet dependency range: `[17.0.0,19.0.0)`.

## Install

```bash
dotnet add package UMBFY.Umbraco.MediaOrder
```

Consumers do not need Node.js.

## Usage

Open **Media** in the backoffice. The toolbar layout is:

```text
[ Create ] [ Search... ] [ Upload Date ▼ ] [ ↓ ] [ View ]
```

Available fields:

- Name (`name`, default ASC)
- Upload Date (`createDate`, default DESC)
- File Size (`umbracoBytes`, default DESC)

Changing sort resets pagination to page 1 via `setFilter({ orderBy, orderDirection, skip: 0 })` on `UMB_MEDIA_COLLECTION_CONTEXT`. After upload, the listing returns to **Upload Date descending** so newly uploaded images appear first.

## User story coverage

| Step | Behavior |
| --- | --- |
| Open Media | Sort control appears after search in the native Media toolbar |
| Upload images | Listing reloads with **Upload Date ↓** so new files appear first |
| Open Sort dropdown | **Name**, **Upload Date**, **File Size** |
| Change sort / direction | Server-side reorder via collection API; pagination resets to page 1 |

## Configuration

```json
{
  "UMBFY": {
    "MediaOrder": {
      "DefaultSortField": "createDate",
      "DefaultSortDirection": "desc",
      "RememberUserChoice": true,
      "MaxPageSize": 100
    }
  }
}
```

| Setting | Default | Description |
| --- | --- | --- |
| `DefaultSortField` | `createDate` | Initial sort field |
| `DefaultSortDirection` | `desc` | Initial sort direction |
| `RememberUserChoice` | `true` | Persist editor choice in namespaced local storage |
| `MaxPageSize` | `100` | Upper bound validated for future server endpoints |

## Development

Client assets are built into the RCL `wwwroot` folder (served as `/App_Plugins/UMBFY.MediaOrder/`).

```powershell
# From repo root — Vite only
npm ci
npm run build:media-order

# Preferred — MSBuild runs the npm client build automatically, then packs static web assets
dotnet build src/Extensions/MediaOrder/UMBFY.Umbraco.MediaOrder/UMBFY.Umbraco.MediaOrder.csproj -c Release
dotnet pack src/Extensions/MediaOrder/UMBFY.Umbraco.MediaOrder/UMBFY.Umbraco.MediaOrder.csproj -c Release
```

Skip the client build when assets are already current:

```powershell
dotnet build ... -p:SkipClientBuild=true
```

Or:

```powershell
.\scripts\Pack-Extension.ps1 -Name MediaOrder
```

## Documentation

- Ecosystem guide: [docs/packages/MediaOrder](../../../docs/packages/MediaOrder/README.md)
- Testing: [docs/TESTING.md](docs/TESTING.md)
- Release tags: `MediaOrder/vX.Y.Z` — see [RELEASING.md](../../../docs/publishing/RELEASING.md)

## Support / Feedback

Report bugs and suggestions on the shared UMBFY packages tracker:

- Issues / bugs / suggestions: [UMBFY-Packages issues](https://github.com/UMBFY/UMBFY-Packages/issues)
- Source repository: [UMBFY.Umbraco.Ecosystem](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem)

## Known limitations

- Sorting applies to the native `Umb.Collection.Media` collection only.
- Upload Date (`createDate`) and File Size (`umbracoBytes`) are enabled by a package `IMediaListViewService` decorator so Media list-view columns are not mutated.
- Playwright visual validation requires a running Umbraco site and credentials supplied through environment variables.

## Identity

| | |
| --- | --- |
| NuGet | `UMBFY.Umbraco.MediaOrder` |
| Alias prefix | `Umbfy.MediaOrder` |
| Static assets | `/App_Plugins/UMBFY.MediaOrder/` |
