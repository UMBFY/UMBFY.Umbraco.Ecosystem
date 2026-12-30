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

Run the 17 validation host (fresh SQLite `Umbraco_v17.sqlite.db`, not the v18 database):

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

### 2.0 finalization checklist

Browse, Collections and Insights:

1. **Insights:** the health card says *Index is up to date* within a minute or two of start; *Rebuild index* (admin)
   shows progress and finishes; action cards open the matching collection.
2. **Collections:** grid shows thumbnails; table shows type names (never `umbracoMedia…` aliases); paging (25/50/100)
   and search work; select items → Favorite / Rename / Move / Export CSV.
3. **Browse:** set a filter → *Apply in Collections* opens Collections with that filter and creates no saved search;
   *Save search* opens a dialog; *Open Collections* navigates.
4. **Restricted user** (media start node = one folder): Collections/Insights show only that folder; *Import folder*
   starts from their own folder. The media picker lists only their start nodes, for start nodes set on the user and on a
   user group; a data type with *Ignore User Start Nodes* lists everything.
5. **Content-only user** (no Media section): every `umbfy/media-order/*` endpoint returns 403.

Smart Folder Import (use a folder with sub-folders, a `.DS_Store`, an `.exe` and two files with the same base name):

1. Preview shows folders to create, files to upload, the `.exe` as *Not allowed*, system files skipped, and
   `logo (1)` for the same-name pair.
2. Import completes; the tree and Browse refresh; *View imported media* lists exactly the imported files.
3. Re-import the same folder with *Merge* + *Rename*: folders are merged, files arrive as `name (1)`.
4. Re-import with *Merge* + *Skip*: nothing to import (Start disabled).
5. Cancel mid-import: in-flight uploads stop; the summary says *Cancelled*; already-imported items remain.
6. Kill the network for one upload (DevTools offline) → *Retry failed* imports only that file, without duplicates.
7. *Download report* contains paths, actions, statuses and media keys — no server paths.

### Live validation script used for the finalization PR

`artifacts/media-order-v2/` (git-ignored) holds the screenshots. The run used the disposable validation host
(`UMBFY_CI_DISPOSABLE=true`, SQLite, unattended install with generated credentials that are not logged) and a
Playwright script that drives the real backoffice: Browse → Import folder → preview → import → Collections → Insights,
then imports of 100 / 500 / 1000 generated files for timing.

### Smart Media Picker checklist

1. Create a data type with *UMBFY Smart Media Picker*; set *Upload folder* and `Pages/{ContentKey}`.
2. On a new (unsaved) page upload a file: it is selected and lands in the upload folder; the notice says why.
3. Save, upload several files: a `Pages/<page key>` folder appears; files are selected in the order chosen.
4. *Upload folder*: the wizard opens with the property's destination; *Use imported media* selects the files; with a
   maximum set, the notice names every file that was not selected.
5. Remove an item: it leaves the property, the media item stays. Drag cards to reorder; save and reload.
6. Drop a file onto the property. Try a disallowed extension and a file larger than the property's limit.
7. Inside a Block List / Block Grid block, repeat an upload; save and reload.
8. Publish and render `Model.Value<IEnumerable<MediaWithCrops>>("alias")` in a template.
9. As an editor whose media start node excludes the upload folder: upload is refused, nothing is created. As a
   Content-only editor: no upload buttons.
