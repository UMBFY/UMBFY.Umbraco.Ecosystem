# Media Order — quick start

Turns Umbraco's Media library into something you can actually work in: sort and filter properly, find duplicates,
upload whole folders, rename in bulk, and replace a file without breaking the item it belongs to.

It adds to the Media section — it does not replace Umbraco's tree, upload or permissions.

| | |
| --- | --- |
| NuGet | `UMBFY.Umbraco.MediaOrder` |
| Umbraco | 17.x and 18.x (`[17.0.0,19.0.0)`) |
| Backoffice | **Media** → Browse, Collections, Insights |
| Assets | `/App_Plugins/UMBFY.MediaOrder/` |

## 1. Install

```bash
dotnet add package UMBFY.Umbraco.MediaOrder
```

Restart the site so the migration can create its `umbfyMediaOrder*` tables (SQL Server and SQLite).

## 2. Let the index warm up

Existing media is indexed in the background after install — file sizes, dimensions and a SHA-256 fingerprint for
duplicate detection. Hashing happens **off** the request path, so browsing is never blocked by it.

Until it finishes, advanced sorts fall back safely (you get a list, not a blank page) and Insights totals climb as
items are read. Watch progress in **Media → Insights**.

## 3. Where things are

| Where | What |
| --- | --- |
| **Media → Browse** | The normal library, plus the Media Order toolbar: search, sort, filter chips, **Import folder**. |
| **Media → Collections** | Smart collections (recently uploaded, large files, duplicates, missing metadata, needs attention), your saved searches, grid or table view, and bulk actions. **Advanced filters run here.** |
| **Media → Insights** | Index health, **Rebuild index**, totals, type breakdown, largest files, duplicate groups, CSV export. |
| Right-click a media item | **Replace file…** |
| Right-click Media root or a folder | **Import folder…** |

> **Browse vs Collections.** Browse is Umbraco's own list with a toolbar on top; the advanced filters apply in
> Collections. If you build a filter in Browse, use **Apply in Collections** to carry it over. Knowing this up front
> saves confusion.

## 4. Uploading a folder

**Import folder…** on the Media root or any folder keeps your folder hierarchy. You choose the destination, whether
to include the top folder, and what to do about name clashes (merge / unique name / skip for folders; rename / keep
both / skip for files). You get a preview tree, live progress, cancel, retry-failed and a CSV report.

**Nothing is ever overwritten.** Clashes are resolved when the import is planned.

> Large imports want **SQL Server**. On SQLite, Umbraco's own cache sync can stall under sustained media creation.
> See [`docs/FOLDER-IMPORT.md`](../../../src/Extensions/MediaOrder/docs/FOLDER-IMPORT.md).

## 5. Letting editors upload from the content editor

Add the **UMBFY Smart Media Picker** data type (**Settings → Data Types**) to a property. Editors can then pick
existing media, upload files, upload a folder, or drag and drop — without leaving the page they are editing.

It stores **native Media Picker values**, so Razor, the Delivery API, crops and focal points keep working exactly as
before. You can swap back to the stock picker at any time without migrating data.

## 6. Settings

Everything is optional; every feature flag defaults to on.

```json
{
  "UMBFY": {
    "MediaOrder": {
      "DefaultSortField": "createDate",
      "DefaultSortDirection": "desc",
      "MaxPageSize": 100,
      "DuplicateDetectionEnabled": true,
      "MetadataIndexingEnabled": true,
      "InsightsEnabled": true,
      "FolderImportEnabled": true,
      "MaxImportFiles": 1000,
      "MaxIndexedFileSizeBytes": 104857600,
      "LargeFileThresholdBytes": 10485760
    }
  }
}
```

Default sort stays **newest upload first**, so fresh uploads appear at the top. The full list of keys is in the
[package README](../../../src/Extensions/MediaOrder/README.md#configuration).

## Permissions

Everything requires **Media** section access. Editors restricted to a media start node see only their own folders,
and their totals are labelled as scoped. **Rebuild index** additionally requires unrestricted media access, because
it re-reads the whole library. CSV exports never include storage paths and only contain items the user may see.

## Common problems

| Symptom | Cause |
| --- | --- |
| Insights shows far fewer items than you have | The background index is still running. Check Insights; rebuild if it has stalled. |
| Advanced filters seem to do nothing in Browse | They apply in Collections — use **Apply in Collections**. |
| "Potentially unused" returns nothing | That query needs Content Guard installed. Without it, it returns empty rather than guessing. |
| Folder import stalls on SQLite | Known SQLite limitation — see step 4. |
| Replacing a file changed a URL | Expected: the item is kept, but URLs and crops can change. The dialog warns before you commit. |

## Next

- Package reference: [`src/Extensions/MediaOrder/README.md`](../../../src/Extensions/MediaOrder/README.md)
- Folder import: [`docs/FOLDER-IMPORT.md`](../../../src/Extensions/MediaOrder/docs/FOLDER-IMPORT.md)
- Smart Media Picker: [`docs/SMART-MEDIA-PICKER.md`](../../../src/Extensions/MediaOrder/docs/SMART-MEDIA-PICKER.md)
- Contributor notes: [README.md](README.md)
