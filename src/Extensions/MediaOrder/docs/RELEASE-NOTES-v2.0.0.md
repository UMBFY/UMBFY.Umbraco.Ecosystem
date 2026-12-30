# Media Order for Umbraco 2.0.0 — release notes

Media Order 2.0 turns the Umbraco Media section into a productivity workspace for editors, without replacing it.
Works with **Umbraco 17.x and 18.x**. Free, with no licence or account needed. Installs the UMBFY Hub (also free); Content Guard is optional.

## Highlights

- **Smart Folder Import.** Upload a whole folder from your computer and keep its structure. Preview the folders and files
  first, choose what happens when names already exist (nothing is ever overwritten), see which files already exist with
  identical content, follow progress, cancel, retry failed files and download a report.
- **Collections.** Thumbnail grid and table, smart collections (recently uploaded, recently modified, large files,
  favorites, exact duplicates, missing metadata, needs attention), saved searches, search, sort, type filter, paging,
  quick preview and bulk favorite / rename / move / CSV export.
- **Insights.** Index health at a glance, a one-click index rebuild for administrators, and cards that take you
  straight to large files, duplicates, missing metadata and unreadable files. Type breakdown, largest files, recent
  uploads and a CSV report.
- **Sorting and filtering in Browse.** Name, upload date, last modified, size, dimensions, resolution, extension,
  media type and manual order; advanced filters open in Collections (once, or as a saved search).
- **Replace file.** Swap the file behind a media item while keeping the item, with a before/after comparison and
  warnings about URL and crop changes.
- **Media Picker.** The picker gains Media Order sorting and search while keeping native selection behaviour.
- **Smart Media Picker property editor.** Choose media, upload files or a whole folder, or drag files in — straight from
  the page being edited. Uploads can go to a folder per page (`Products/{ContentKey}`) and are selected automatically
  within the property's limits. It stores normal Media Picker values, so templates and the Delivery API need no changes.

## Fixed since 0.1.1

- **Umbraco 17.0 and 17.1:** the Media section was blank. It now works from 17.0.0.
- **Media start nodes:** the media picker was empty for users limited to certain folders. It now lists the same folders as
  the native picker, and uploads go to a folder the user can use.

## Security and reliability

- Every endpoint requires Media section access; changes and library-wide figures require the Media section itself.
- Results and figures are limited to the user's media start nodes; the recycle bin is excluded.
- Uploads and replacements follow the site's `AllowedUploadedFileExtensions` / `DisallowedUploadedFileExtensions`
  plus a built-in deny list (executables, server-side code, configuration files).
- Fingerprinting (SHA-256), the initial index of existing media and clean-up run in the background on the scheduling
  server, never during save.

## Requirements and upgrade

- Umbraco CMS 17.x or 18.x, .NET 10. SQL Server / Azure SQL recommended; SQLite supported for development and small
  imports (see [FOLDER-IMPORT.md](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/blob/main/src/Extensions/MediaOrder/docs/FOLDER-IMPORT.md#databases)).
- Package migrations run automatically and are additive. See [UPGRADE.md](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/blob/main/src/Extensions/MediaOrder/docs/UPGRADE.md) for permission changes.

## Known limitations

- A new Umbraco 17.3.0 site without a `wwwroot/media` folder stops at startup; create the folder or use another version.
- Browsers do not report empty folders, so folder import cannot create folders that contain no files.
- "Potentially unused" media needs UMBFY Content Guard; without it that collection stays empty rather than guessing.
- Large folder imports on SQLite can make Umbraco's cache sync stall; use SQL Server for large imports.
