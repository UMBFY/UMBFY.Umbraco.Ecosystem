# Media Order for Umbraco

Adds **Upload Date (newest first by default)**, **Name**, and **File Size** sorting to the native Umbraco Media library using server-side collection ordering.

**Documentation:** https://docs.umbfy.com/media-order/  
**Issues / feedback:** https://github.com/UMBFY/UMBFY-Packages/issues

## Supported Umbraco versions

- Umbraco CMS **17.x**
- Umbraco CMS **18.x**

NuGet dependency range: `[17.0.0,19.0.0)`.

## Install

```bash
dotnet add package UMBFY.Umbraco.MediaOrder
```

Consumers do not need Node.js.

Full install guide: https://docs.umbfy.com/media-order/installation/

## Usage

Open **Media** in the backoffice. The toolbar layout is:

```text
[ Create ] [ Search... ] [ Upload Date ▼ ] [ ↓ ] [ View ]
```

Available fields:

- Name (`name`, default ASC)
- Upload Date (`createDate`, default DESC)
- File Size (`umbracoBytes`, default DESC)

Changing sort resets pagination to page 1. After upload, the listing returns to **Upload Date descending** so newly uploaded images appear first.

Quick start: https://docs.umbfy.com/media-order/quick-start/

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

Configuration reference: https://docs.umbfy.com/media-order/configuration/

## Documentation

| Topic | URL |
| --- | --- |
| Sorting | https://docs.umbfy.com/media-order/sorting/ |
| Upload folders | https://docs.umbfy.com/media-order/upload-folders/ |
| Troubleshooting | https://docs.umbfy.com/media-order/troubleshooting/ |
| FAQ | https://docs.umbfy.com/media-order/faq/ |

## Support / Feedback

This package’s public docs and issue tracker live in **UMBFY-Packages** (public):

- Documentation: https://docs.umbfy.com/media-order/
- Issues / bugs / suggestions: https://github.com/UMBFY/UMBFY-Packages/issues
- Reporting guide: https://docs.umbfy.com/shared/reporting-issues/

Do not post passwords, connection strings, API keys, license keys, or other secrets in public issues.

## Known limitations

- Sorting applies to the native `Umb.Collection.Media` collection only.
- Upload Date (`createDate`) and File Size (`umbracoBytes`) are enabled by a package `IMediaListViewService` decorator so Media list-view columns are not mutated.

## Identity

| | |
| --- | --- |
| NuGet | `UMBFY.Umbraco.MediaOrder` |
| Alias prefix | `Umbfy.MediaOrder` |
| Static assets | `/App_Plugins/UMBFY.MediaOrder/` |

## License

MIT
