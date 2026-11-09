# Changelog

## 1.0.0

Every UMBFY package (Collaboration, Content Guard, Environment Manager, Media Order, Starter Kit) now depends on Hub,
so installing any of them installs Hub.

### Added

- Installation licences carry the plan's capabilities (the package features it includes). They reach
  `UmbfyLicenseInfo.Capabilities` and are kept in the offline cache. This needs `UMBFY.Umbraco.Shared` 1.1.0.
- The Administrators group gets the UMBFY section on first start, so "Connect UMBFY Account" is reachable straight
  after install. This runs once; removing the section from the group later is respected.
- "Connect UMBFY Account" sends the site's address, so the portal's confirmation page shows the domain.
- Registration and heartbeats report the hosting environment (`Development`, `Staging`, `Production`, …).
- Package update status reads as words ("Up to date", "Not listed in the UMBFY portal yet") instead of status codes.
- The Hub's licence context replaces a package's stand-in (`IUmbfyFallbackLicenseContext`, e.g. Environment Manager's)
  whichever composer runs first, so portal licences always reach the packages.
- `IUmbfyLicenseRefresher`: packages can ask for the installation's licences now (the Starter Kit's "Check
  subscription now").

### Changed

- Licences are re-read every 15 minutes by default (`UMBFY:Ecosystem:LicenseCacheMinutes`, was 60), so plan changes,
  suspensions and new assignments reach sites sooner. The 72-hour offline window is unchanged.
- Requires `UMBFY.Umbraco.Shared` 1.1.0 or later (`[1.1.0,2.0.0)`).

## 1.0.0-rc.1

### Changed

- Depends on published `UMBFY.Umbraco.Shared` (`[1.0.0,2.0.0)`)
- Package registration helpers now live in Shared; Hub keeps compatibility wrappers
- Sibling UMBFY packages no longer take a mandatory NuGet dependency on Hub

## 0.1.0

- Initial UMBFY Hub foundation (package registry, Management API, backoffice section).
