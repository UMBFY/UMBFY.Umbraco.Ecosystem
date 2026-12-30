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

## Security and reliability

- Every endpoint requires Media section access; changes and library-wide figures require the Media section itself.
- Results and figures are limited to the user's media start nodes; the recycle bin is excluded.
- Uploads and replacements follow the site's `AllowedUploadedFileExtensions` / `DisallowedUploadedFileExtensions`
  plus a built-in deny list (executables, server-side code, configuration files).
- Fingerprinting (SHA-256), the initial index of existing media and clean-up run in the background on the scheduling
  server, never during save.

## Requirements and upgrade

- Umbraco CMS 17.x or 18.x, .NET 10. SQL Server / Azure SQL recommended; SQLite supported for development and small
  imports (see [FOLDER-IMPORT.md](FOLDER-IMPORT.md#databases)).
- Package migrations run automatically and are additive. See [UPGRADE.md](UPGRADE.md) for permission changes.

## Known limitations

- Browsers do not report empty folders, so folder import cannot create folders that contain no files.
- "Potentially unused" media needs UMBFY Content Guard; without it that collection stays empty rather than guessing.
- Large folder imports on SQLite can make Umbraco's cache sync stall; use SQL Server for large imports.

## Release checklist (owner)

| Item | Evidence | Status |
| --- | --- | --- |
| Unit tests on Umbraco 17 and 18 | `docs/V2-PROGRESS.md` | Passed locally |
| Client typecheck, lint, tests, build | `docs/V2-PROGRESS.md` | Passed locally |
| Migrations on SQL Server and SQLite | `docs/V2-PROGRESS.md` | Passed locally |
| Live backoffice tests on 17 and 18 | `docs/V2-PROGRESS.md`, screenshots in the PR | Passed locally |
| NuGet pack (2.0.0, `[17.0.0,19.0.0)`; packed before the Hub dependency was added) | `docs/V2-PROGRESS.md` | Packed locally, not published |
| CI on GitHub | Actions billing-blocked for the org | **Owner to re-run** |
| Publish to NuGet, tag, Marketplace listing | — | **Owner action** |
