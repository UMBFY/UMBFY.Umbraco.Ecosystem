# UMBFY Smart Media Picker

A property editor for content editors who want to **choose existing media, upload files or upload a whole folder**
without leaving the page they are editing. Part of Media Order 2.0.0 (Umbraco 17 and 18).

It is the native Umbraco Media Picker plus an upload layer. Values are stored exactly like the native picker
(`Umbraco.MediaPicker3`), so Razor, ModelsBuilder, the Delivery API, crops, focal points and reference tracking work
unchanged. See the [ADR](ADR-SMART-MEDIA-PICKER.md) for the design.

## Install

Install `UMBFY.Umbraco.MediaOrder` (2.0.0). It is free: no licence, licence key or UMBFY account is needed. NuGet also
installs the UMBFY Hub, which is free too. Content Guard is optional.

## Create a data type

1. **Settings → Data Types → Create → Data Type**.
2. Choose **UMBFY Smart Media Picker** (group *Media*). Its schema is the native *Media Picker*.
3. Configure, save, and add the data type to a document type, element type or composition like any other editor.

The native picker is not replaced anywhere: only properties that use this data type get the new UI.

## Configuration

Settings from the native Media Picker (same meaning as for the native picker):

| Setting | Notes |
| --- | --- |
| Accepted types | Media types the property accepts. Uploads that become another type stay in Media but are not selected. |
| Pick multiple items | Single or multiple selection. |
| Amount | Minimum / maximum number of items (validated on save by Umbraco). |
| Start node | Where *Choose* starts browsing. |
| Enable Focal Point, Image Crops, Ignore User Start Nodes | As in the native picker. |

Smart Media Picker settings:

| Setting | Default | Notes |
| --- | --- | --- |
| Allow choosing existing media | on | Shows the native *Choose* button (Media Order picker: search, sort, folders). |
| Allow uploading files | on | *Upload files* button. |
| Allow uploading folders | on | *Upload folder* opens the Import Media Folder wizard. |
| Enable drag and drop | on | Drop files (uploaded directly) or folders (opens the wizard with the dropped folder). |
| Select uploaded media | on | Adds uploads to the property (see *Selection rules*). Off = upload to Media only. |
| Allowed file extensions | empty | e.g. `jpg, png, webp`. Only narrows; the site's upload settings always apply. |
| Maximum file size (MB) | 0 | 0 = site limit. |
| Maximum files per upload | 0 | 0 = no property limit; the server's `MaxImportFiles` still applies. |
| Upload folder | empty | Base folder for uploads. Empty = Media root. A user who can't use it uploads to their own media start node instead. |
| Sub-folder pattern | empty | Folders below the upload folder: `{ContentKey}`, `{Year}`, `{Month}`, e.g. `Products/{ContentKey}`. |
| Let editors change the upload folder | on | Within the folders they can access. Off locks uploads to the configured folder. |
| Create the uploaded folder itself | on | Folder uploads: keep the top folder, or only its contents. |
| If a folder / file already exists | merge / rename | Same policies as Smart Folder Import. Existing media is never overwritten. |
| Show file details | on | A *Show file details* table (type, size, dimensions) under the selection. |

Configuration never grants permission: the server checks the user's media start nodes, the site's upload rules,
media type rules and import limits on every request.

## Upload folder and `{ContentKey}`

`{ContentKey}` is the page's **key** (a GUID), not its name, so renaming a page never creates a second folder. A page
that has not been saved yet has no permanent key: uploads then go to the upload folder and the editor is told why.
The folder chain is created through Umbraco (`IMediaEditingService`) only when the user may create media there.

Inside Block List / Block Grid, `{ContentKey}` is the key of the document that contains the block.

## Selection rules

- **Multiple:** existing items stay; uploads are added in the order the files were selected; duplicates are dropped;
  items of a type the property does not accept are not selected; nothing beyond the maximum is added and every item
  that was not selected is listed by name. Before uploading, the picker refuses a batch that cannot fit.
- **Single:** one uploaded file replaces the selection. Several files are refused up front (*Upload one file*); a folder
  upload with several files selects none and asks the editor to choose one with *Choose*.
- Removing an item only removes the reference; the media item stays in the Media library.
- Uploads are saved in Media immediately; the **selection** is saved with the page. Leaving without saving keeps the
  uploaded media but not the selection.

## Using the value

Razor (value converter of the native picker):

```cshtml
@using Umbraco.Cms.Core.Models
@{
    var gallery = Model.Value<IEnumerable<MediaWithCrops>>("gallery");
    var hero = Model.Value<MediaWithCrops>("hero");
}
<img src="@hero?.GetCropUrl(width: 1200)" alt="@hero?.Name" />
@foreach (var image in gallery ?? Enumerable.Empty<MediaWithCrops>())
{
    <img src="@image.GetCropUrl(width: 400)" alt="@image.Name" loading="lazy" />
}
```

ModelsBuilder generates the same types as for the native picker. The Delivery API returns the native media picker
output (`id`, `name`, `mediaType`, `url`, `crops`, `focalPoint`, …). Stored JSON:

```json
[{ "key": "…", "mediaKey": "…", "mediaTypeAlias": "Image", "crops": [], "focalPoint": null }]
```

## Switching an existing property to the Smart Media Picker

Because the value format is identical, an existing *Media Picker* data type can be switched to this UI:

1. Back up the database.
2. Open the data type and change its property editor UI to *UMBFY Smart Media Picker* (the schema stays
   `Umbraco.MediaPicker3`). Configure the upload settings.
3. Open a few pages that use it and check the selection; no content migration is needed.

To switch back, change the UI to *Media Picker*; the upload settings are ignored by the native UI. Media Order never
changes data types or content automatically.

## Permissions

- Uploading requires access to the **Media section** (the import API policy) and a destination inside the user's media
  start nodes. When the configured folder is outside them, uploads go to the user's own start node (the first by name when
  there are several); the property shows which folder is used. The server checks this again on every upload.
- Choosing existing media follows the native picker rules (start nodes, *Ignore User Start Nodes*).

## Known limitations

- Browsers do not report empty folders, so folder uploads cannot create folders without files.
- A single picker does not choose one of several uploaded files for the editor.
- Large folder uploads on SQLite: see [FOLDER-IMPORT.md](FOLDER-IMPORT.md#databases).
- File details come from the Media Order index; very new files may show “—” until they are indexed.

## Troubleshooting

| Symptom | Fix |
| --- | --- |
| No *Upload* buttons | The user lacks Media section access, the property is read-only, or uploads are turned off in the data type. |
| Uploads go to another folder than the configured one | The editor's media start nodes don't include it, so their own folder is used. Extend their start nodes or change the upload folder. |
| *You can't add media to the Media root* | The user has no media start node at all. Set one on the user or a user group. |
| Uploaded but not selected | The media type is not accepted by the property, or the maximum was reached — the notice lists each file. |
| Files rejected | Extension or size not allowed by the property or the site (`AllowedUploadedFileExtensions`). |
