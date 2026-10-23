# Changelog

## Unreleased

### Added

- Installation licences carry the plan's capabilities (the package features it includes). They reach
  `UmbfyLicenseInfo.Capabilities` and are kept in the offline cache. This needs `UMBFY.Umbraco.Shared` 1.1.0; with
  1.0.0 the capabilities are simply absent and packages treat the plan as unrestricted.

## 1.0.0-rc.1

### Changed

- Depends on published `UMBFY.Umbraco.Shared` (`[1.0.0,2.0.0)`)
- Package registration helpers now live in Shared; Hub keeps compatibility wrappers
- Sibling UMBFY packages no longer take a mandatory NuGet dependency on Hub

## 0.1.0

- Initial UMBFY Hub foundation (package registry, Management API, backoffice section).
