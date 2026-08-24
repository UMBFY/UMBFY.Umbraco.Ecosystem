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

Open **Media** in the backoffice. A compact control appears in the collection toolbar:

```text
Sort by: [ Upload Date ▼ ] [ ↓ ]
```

Available fields:

- Name
- Upload Date (`createDate`)
- File Size (`umbracoBytes`)

Changing sort resets pagination to page 1. Upload completion reloads the collection through Umbraco's native entity reload event while preserving the active sort.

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

## Testing

See [docs/TESTING.md](docs/TESTING.md).

## Known limitations

- Sorting applies to the native `Umb.Collection.Media` collection only.
- File size sorting relies on Umbraco's native media collection pipeline; the package ensures the built-in Media list view includes `umbracoBytes` so server-side ordering remains supported.
- Playwright visual validation requires a running Umbraco site and credentials supplied through environment variables.

## Identity

| | |
| --- | --- |
| NuGet | `UMBFY.Umbraco.MediaOrder` |
| Alias prefix | `Umbfy.MediaOrder` |
| Static assets | `/App_Plugins/UMBFY.MediaOrder/` |
