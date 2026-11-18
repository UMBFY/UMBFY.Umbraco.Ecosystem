# ADR: Smart Media Picker property editor

Status: accepted (Media Order 2.0.0). Branch: `feature/media-order-v2-finalization`.

## Context

Editors want to pick existing media **and** upload files or whole folders without leaving the content editor. The
package already has a Media Picker modal override (sorting, search, folders), the Smart Folder Import service and modal
(planning, conflicts, idempotent creation, permissions, history) and the metadata index.

## Audit findings (Umbraco 17.0–18.x)

- Property editors are split into a server **schema** (`propertyEditorSchema`, e.g. `Umbraco.MediaPicker3`: value
  validation, value converter, references, Delivery API) and a client **UI** (`propertyEditorUi`) bound to a schema
  through `meta.propertyEditorSchemaAlias`. Schema settings (accepted types, multiple, amount, start node, focal point,
  crops, ignore user start nodes) are shown for every UI bound to that schema; UI settings are added next to them.
- The native UI (`Umb.PropertyEditorUi.MediaPicker`) is a thin wrapper around the exported `umb-input-rich-media`
  element (cards, picker modal, remove, drag-to-reorder, focal point and crop editing, min/max validation).
- Value shape of `Umbraco.MediaPicker3`: `[{ key, mediaKey, mediaTypeAlias, focalPoint, crops }]`.

## Decision

1. **Reuse the native schema.** The Smart Media Picker is a new property editor **UI**
   `Umbfy.MediaOrder.SmartMediaPicker` with `propertyEditorSchemaAlias: "Umbraco.MediaPicker3"`. No custom schema, no
   custom value converter, no data migration: values are native Media Picker values, so Razor
   (`IEnumerable<MediaWithCrops>` / `MediaWithCrops`), ModelsBuilder, the Delivery API, reference tracking, server
   validation of accepted types and amount, start nodes, crops and focal points all behave exactly as for the native
   picker. A data type can be switched between the native UI and this UI without touching content.
2. **Compose, don't fork.** The UI renders the native `umb-input-rich-media` for selection, cards, reorder, focal point
   and crops (the Browse dialog is the package's Media Picker override), and adds an upload layer around it:
   *Upload files*, *Upload folder* and drag-and-drop.
3. **One upload engine.** File uploads run through the Smart Folder Import pipeline (`plan` → `start` → per-file
   temporary upload + `files/{id}` → `complete`) via the shared `ImportRunner`; *Upload folder* opens the existing
   Import Media Folder modal in a selection mode that returns the created items. No second upload service.
4. **Destinations.** A configurable base folder plus an optional pattern of folder names (`{ContentKey}`, `{Year}`,
   `{Month}`); the server resolves or creates that folder chain through `IMediaEditingService`
   (`import/destination`), with the same start-node checks as every import. `{ContentKey}` uses the stable document
   key, never the name; for content that has not been saved yet the base folder is used and the editor is told why.
5. **Selection rules** (client, pure and unit-tested): new items append in file order, duplicates by media key are
   dropped, the property's media type filter and maximum are respected and anything not selected is reported by name
   (never silently truncated); a single picker selects an upload only when exactly one eligible file was created.
6. **Configuration never grants permission.** UI settings (extensions, size, counts, depth) only narrow what the
   browser sends; the server still applies the site upload rules, media type rules, import limits and start nodes.

## Consequences

- Works wherever the native picker works (document and element types, compositions, Block List/Grid, variants).
- Upload settings are stored with the data type configuration next to the native settings; the native UI ignores them.
- The UI depends on `umb-input-rich-media`, a public export of `@umbraco-cms/backoffice/media`; it is re-validated on
  Umbraco 17 and 18 (live tests in `V2-PROGRESS.md`).
