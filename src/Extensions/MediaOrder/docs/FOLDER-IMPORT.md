# Smart Folder Import

Upload an entire folder from your computer into the Media Library and keep its structure.

## Where to find it

| Entry point | Destination |
| --- | --- |
| **Media → Browse → Import folder** (toolbar) | The folder you are looking at |
| **Media → Collections → Import folder** | You choose |
| **Actions menu (…) on the Media root or a folder → Import folder…** | That folder |

## Steps

1. **Choose a folder** with *Choose folder*, or drag a folder onto the drop area. The selection shows its file count,
   folder count and size. Browsers that cannot pick folders fall back to choosing several files (imported without
   sub-folders). Browsers do not report **empty folders**, so folders without files are not created.
2. **Choose where it goes.** Media root or any folder you have access to (*Change*). Turn off *Create the
   “…” folder itself* to import only what is inside the selected folder.
3. **Choose what happens on name conflicts.**
   - Folder already exists: **Merge** (default), **Create a new folder with a unique name** (`Photos (1)`), or **Skip**
     (nothing inside it is imported).
   - File already exists: **Rename the incoming file** (default, `logo (1)`), **Keep both with the same name**, or
     **Skip**. Existing media is **never overwritten**; to replace a file use *Replace file…* on the media item.
4. **Check the preview.** Counts of folders to create/merge and files to upload/rename/skip, warnings, everything that
   will not be imported (with the reason), and the folder tree (media type and size per file, *Expand all* /
   *Collapse all*). Changing an option re-checks immediately.
   **Identical content:** before planning, the browser fingerprints the files (SHA-256, one file at a time, files up to
   25 MB and 300 MB in total; skipped where the browser cannot hash). Files whose content already exists in folders you
   can access, or that appear twice in the selection, are flagged *Identical file exists*. They are still imported —
   the hint only helps you decide; review them later under *Exact duplicates*.
5. **Import.** Progress shows the phase (Validating → Creating folders → Uploading files → Finalizing), files and bytes
   done, failures, skipped files and folders ready. *Cancel import* stops new uploads and aborts the ones in flight; items already imported stay.
6. **Summary.** Created / merged / skipped / failed, destination, bytes uploaded, duration, the failure reasons, and:
   *View imported media* (opens Collections filtered to this import), *Retry failed* (re-runs only failed files in the
   same import), *Download report* (CSV) and *Close*.

## What is skipped or rejected

| Case | Result |
| --- | --- |
| `.DS_Store`, `Thumbs.db`, `desktop.ini`, dot-files, `~$` office lock files | Skipped (warning in preview) |
| Extension not allowed by `Umbraco:CMS:Content:AllowedUploadedFileExtensions` / `DisallowedUploadedFileExtensions`, or on the package deny list (`exe`, `dll`, `cshtml`, `config`, …) | Not allowed |
| No media type for the extension is allowed in that folder | Not allowed |
| Deeper than `MaxImportDepth` folder levels | Not allowed |
| Path with `..`, `.`, empty segments, absolute paths, control characters, names over 255 characters | Not allowed |

## Limits and options (`UMBFY:MediaOrder`)

| Option | Default | Range | Meaning |
| --- | --- | --- | --- |
| `FolderImportEnabled` | `true` | | Turns the feature (API and UI) on or off |
| `MaxImportFiles` | `1000` | 1–10000 | Files per import (larger folders: import sub-folders separately) |
| `MaxImportFolders` | `250` | 1–5000 | Folders per import |
| `MaxImportDepth` | `10` | 1–32 | Folder levels below the imported root |
| `ImportUploadConcurrency` | `3` | 1–8 | Parallel uploads from the browser |

Umbraco's own request-size limits still apply to each file (`Umbraco:CMS:Runtime:MaxRequestLength` / Kestrel / IIS).

## How it works

- The browser sends only paths and sizes to **plan**. The server validates paths, limits, upload rules, allowed media
  types per destination, and conflicts against the media tree, and returns the plan. Nothing changes.
- **Start** records the import (`umbfyMediaOrderImport`, `umbfyMediaOrderImportItem`): choices, counts and per-item
  outcomes only. No file data and no server storage paths are stored.
- Folders are created through `IMediaEditingService`. Each file is uploaded to Umbraco's **temporary-file API**
  (the same as the native upload), then turned into media through `IMediaEditingService`, so validation, allowed child
  types and notifications all apply.
- Uploads run in parallel; the short media-creation step runs one at a time per server, like Umbraco's own drop zone.
- **Idempotent:** each item is keyed by (import id, item id) and gets a deterministic media key. A retried request or
  double submit returns the item created the first time instead of creating a duplicate.
- **Permissions:** Media section access is required; the destination must be inside the user's media start nodes;
  only the user who started an import can see or continue it.
- New media are indexed with the import id, which is what *View imported media* filters on.

## API (`/umbraco/management/api/v1/umbfy/media-order/import`)

| Method | Path | Purpose |
| --- | --- | --- |
| POST | `plan` | Validate and preview (no changes) |
| POST | `start` | Record the import (idempotent per `operationKey`) |
| POST | `{operationKey}/folders` | Create or reuse every planned folder (safe to repeat) |
| POST | `{operationKey}/files/{clientItemId}` | Create one media item from `{ temporaryFileId }` (safe to repeat) |
| POST | `{operationKey}/complete` | Record browser-side failures and finish |
| POST | `{operationKey}/cancel` | Stop the import |
| GET | `{operationKey}` | Status and per-item results |
| GET | `{operationKey}/report` | CSV report |
| GET | `history?take=10` | The current user's recent imports |

Errors are returned as problem details with a user-facing `title` and a `code` (for example `TooManyFiles`,
`DestinationNotAllowed`, `Cancelled`).

## Databases

- **SQL Server / Azure SQL:** recommended. Measured locally: 1000 files in about a minute with no failures
  (see [V2-PROGRESS.md](V2-PROGRESS.md)).
- **SQLite:** supported for development and small folders. The browser uploads one file at a time there. Large imports
  can make Umbraco's own cache-instruction sync stall on SQLite (an Umbraco/SQLite limitation, not specific to this
  package); affected files fail with a retryable error — use *Retry failed*, or import in smaller folders.

## Troubleshooting

| Symptom | Cause / fix |
| --- | --- |
| *Folder import is turned off for this site* | `UMBFY:MediaOrder:FolderImportEnabled` is `false` |
| *You can't add media to the Media root* | The user has restricted media start nodes; choose one of their folders |
| Many files *Not allowed* | The extension is not in `AllowedUploadedFileExtensions` (or is disallowed), or no media type for it is allowed in that folder |
| *The file was rejected by the server (type or size not allowed)* | Upload larger than the site's request limit, or a blocked type; raise `MaxRequestLength` or skip the file |
| Files fail with *could not be created* on SQLite during big imports | See *Databases* above; retry, or use SQL Server |
| *View imported media* shows fewer items than created | The index catches up in the background (Insights shows progress); refresh after a minute |
