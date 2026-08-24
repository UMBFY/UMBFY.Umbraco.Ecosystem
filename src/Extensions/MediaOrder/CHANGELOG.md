# Changelog

## 0.1.0 - 2026-08-24

### Added

- Native Media library sort control for Name, Upload Date (`createDate`), and File Size (`umbracoBytes`).
- Default sort: Upload Date descending so newly uploaded media appears first.
- Server-side collection ordering through Umbraco's media collection filter API.
- Editor preference persistence via namespaced local storage (`umbfy.mediaOrder.field`, `umbfy.mediaOrder.direction`).
- Strongly typed package options with startup validation.
- Startup component that ensures the built-in Media list view includes required sort properties.
- Management API configuration endpoint for backoffice defaults.
- Client unit tests, .NET unit tests, Playwright visual validation scaffold, and package validation integration.

### Compatibility

- Targets Umbraco 17.x and 18.x (`[17.0.0,19.0.0)`).
