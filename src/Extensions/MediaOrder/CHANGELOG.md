# Changelog

## 0.1.0 - 2026-08-24

### Fixed

- File Size sort now uses numeric `umbracoBytes` (SQL stored the value as text, so megabyte files did not sort first or last).

- Native Media library sort control for Name, Upload Date (`createDate`), and File Size (`umbracoBytes`).
- Default sort: Upload Date descending so newly uploaded media appears first.
- Upload completion re-applies Upload Date descending so new files stay at the top.
- Server-side collection ordering through Umbraco's media collection filter API.
- `IMediaListViewService` decorator for `createDate` / `umbracoBytes` without mutating Media list-view columns (uses `GetByIds` for Umbraco 17/18 parent resolution).
- Capability layer + invalid localStorage recovery so unsupported `orderBy` never blanks Media.
- Editor preference persistence via namespaced local storage (`umbfy.mediaOrder.field`, `umbfy.mediaOrder.direction`).
- Strongly typed package options with startup validation.
- Client unit tests, .NET unit tests, Playwright visual validation scaffold, and package validation integration.

### Compatibility

- Targets Umbraco 17.x and 18.x (`[17.0.0,19.0.0)`).
