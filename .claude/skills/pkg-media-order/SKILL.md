---
name: pkg-media-order
description: Working on UMBFY.Umbraco.MediaOrder (src/Extensions/MediaOrder): server-side Media library sorting (Upload Date newest first, Name, File Size) and its backoffice toolbar. Use for any change there; also the smallest reference package for the standard package layout.
---

# Media Order

Adds Upload Date (default, newest first), Name and File Size sorting to the native Media library with server-side
collection ordering. The reference example of a minimal, well-formed UMBFY package.

## Structure (`UMBFY.Umbraco.MediaOrder/`)

`Services/` (`MediaOrderMediaListViewService`, `MediaFileSizeSort`, `MediaOrderConfigurationService`) ·
`Composers/MediaOrderComposer.cs` · Hub integration (`HubRegistration/`, `HubConfiguration/`, `HubDiagnostics/`) ·
`ViewModels/` · `Client/` (toolbar).

## Invariants

- Sort fields: `name` (asc), `createDate` (desc), `umbracoBytes` (desc). Changing sort resets to page 1; after upload
  the listing returns to Upload Date descending.
- Ordering is server-side and paged; `MaxPageSize` bounds requests.
- Editor choice persists in **namespaced** local storage when `RememberUserChoice` is on.
- Config section `UMBFY:MediaOrder` (`DefaultSortField`, `DefaultSortDirection`, `RememberUserChoice`, `MaxPageSize`).

## Tests

`src/Extensions/MediaOrder/tests/UMBFY.Umbraco.MediaOrder.Tests`, `.Umbraco17.Tests`, and
`src/Extensions/MediaOrder/tests/visual-validation` for the toolbar. Docs: `docs/packages/MediaOrder/`, `src/Extensions/MediaOrder/docs/TESTING.md`.
