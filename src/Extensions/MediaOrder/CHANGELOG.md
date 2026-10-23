# Changelog

## 0.2.0

### Changed

- **Installs the UMBFY Hub:** the package now depends on `UMBFY.Umbraco.Hub` (`[1.0.0,2.0.0)`), so the UMBFY section, "Connect UMBFY Account", licences and update checks come with it. Nothing contacts the UMBFY portal until the site is connected.

## 0.1.0 - 2026-08-24

### Added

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
