# Changelog

## Unreleased

### Added

- Add optional package-owned contextual child navigation (`childrenElement` registered `umbfy-…` tag on an item). The Hub supplies the parent address only while active; the child owns scoped loading, and other package items are unchanged.

### Fixed

- **Dashboard and Licences layout at narrower widths.** Their breakpoints measured the browser window instead of the
  space beside the section tree, so at a window width of about 1100 to 1400px the installed packages table ran under
  the Account card. The Hub's pages now use container queries: the side column moves below once the page is narrower
  than 64rem, the packages table scrolls instead of overflowing, and package details stack below 45rem.

### Changed

- **Package icons.** The Packages page, the Dashboard's installed packages and Settings show each package's
  `IUmbfyPackage.Icon` instead of its initials. Only a plain image path on the site is loaded (`/App_Plugins/…`,
  `.svg`, `.png` or `.webp`); anything else, or a file that fails to load, falls back to the initials. Every UMBFY
  package now supplies its brand icon (`assets/package-icon.svg`, from `tools/package-icons`).

## 1.2.0

### Added

- **Connect account works right after installing.** The Hub ships with the UMBFY addresses
  (`https://api.umbfy.com/`, `https://portal.umbfy.com/`), so a site no longer needs `UMBFY:Ecosystem` in appsettings.
  Settings a site already has keep working, and `UMBFY:Ecosystem:Enabled: false` still turns the link off.
- The button also shows on development hosts (localhost, `*.test`, …), as a secondary button: no licence is needed there.
- When the portal's tab is blocked or closed, the account card links to the confirmation page.

### Changed

- **A site registers with UMBFY when an administrator presses Connect account, not when it starts.** Before, a site
  with `UMBFY:Ecosystem:Enabled: true` registered itself on start-up. Sites that already registered keep their
  credentials and do not reconnect.
- Only administrators can connect the account.
- Reports, ratings and anonymous usage statistics treat a site as connected once it has registered through Connect,
  not because the settings are there.

### Fixed

- A connection that cannot be started says why, instead of "request failed (400)".

## 1.1.1

Needs `UMBFY.Umbraco.Shared` 1.2.0, like 1.1.0. Nothing else changes: same contracts, settings and data.

### Fixed

- **The UMBFY login images and logo show under `dotnet run`.** With branding on (the default with the Starter Kit),
  every backoffice image was a 404 when the site ran from its project: Umbraco looked up `/umbraco/../App_Plugins/…`
  among the files packages ship, and that lookup does not resolve `..`. A published site was not affected. The three
  images now ship in `wwwroot/umbraco/umbfy-hub/branding/` and are set as `umbfy-hub/branding/…`, which works in both.
  They are no longer in `/App_Plugins/UMBFY.Hub/assets/branding/`; the login script stays there.

## 1.1.0

Needs `UMBFY.Umbraco.Shared` 1.2.0, so publish that first.

### Added

- **Package settings actions.** A package can add a personal settings button to its page in the Hub's
  Configuration screen with a `umbfyPackageSettingsAction` manifest (`meta`: `packageId`, `label`, optional `title`
  and `description`, and the `modalAlias` of the package's own sidebar modal). The Hub only shows the button and opens
  the modal; the package's modal owns authorization and saving. Collaboration uses it for personal notification
  preferences.
- **UMBFY in the backoffice header.** A round teal button with the UMBFY mark sits next to Umbraco's own header
  buttons. Its badge counts what needs a person and has not been seen in this browser yet: security and critical
  updates, packages reporting a problem, licences that expired, were suspended or are in their grace period, and
  upgrades that **need manual changes** (a breaking release, with its release notes). The badge is red when
  something is critical. Clicking it opens a popover that lists each item and links to it in the UMBFY section; the
  dashboard opens on that package (`?package=<id>`). Opening the popover clears the badge, and a newer version of the
  same update counts as new again. Users without the UMBFY section see no button.
- `GET /umbraco/management/api/v1/umbfy/hub/notifications`: the header app's data. It answers from the Hub's caches
  (the update evaluation and the licence context), and treats "connected" as "has credentials", so it never waits on
  the portal. Only users with the UMBFY section may call it.
- **Licences** page: plan, status and covered sites of every package, with the UMBFY account next to it.
- **Plan allowances.** A package can ask the UMBFY portal how much of a plan's lifetime total a website has left (for
  example "5 created pages on the free plan"), hold units before the work starts and give them back when it fails:
  `IUmbfyAllowanceClient` in Shared. Only ids and counts are sent, never content. No answer is not permission.
- **The licence carries the plan's numbers** (sites covered, limited totals). Without a limit the Hub allows the work
  itself, also while the portal is unreachable. The Dashboard shows how many sites a licence covers.

- **Also send this report to UMBFY** on Support forms of sites that are not connected: one report, the editor's
  choice (off by default), optional reply e-mail, no domain or credentials; `UMBFY:Hub:PublicReports` can turn it off.
  Goes to the platform's public endpoint `POST /api/v1/public/support-reports` and appears in Admin › Support.
- **Backoffice branding (opt-in).** `UMBFY:Hub:Branding:Enabled = true` shows the UMBFY banner and logo on the login
  screen and the UMBFY logo in the backoffice header, on Umbraco 17 and 18. The logos are the current ones with
  "Technology for Growth", as SVG. The install, upgrade and error screens show the white one at a fitting size. It fills only the Umbraco
  `Umbraco:CMS:Content` image settings a site has not set itself, so a client's own logo always wins. The login
  screen also gets the UMBFY look (no decorative curves, navy heading and button, white background) through Umbraco's
  `--umb-login-*` properties (a public login-page script, registered only while
  branding is enabled).
- **Anonymous usage statistics (opt-in).** Off by default; the Dashboard asks an administrator once and **Settings**
  has the switch plus a preview of exactly what is sent: a random id, Umbraco and Hub versions, environment type and
  installed UMBFY package versions, at most weekly, from one server. No domain, user, content or licence data.
  `UMBFY:Hub:UsageStatistics:Allowed = false` removes the option. New endpoint
  `GET/PUT /umbraco/management/api/v1/umbfy/hub/usage-statistics` (Settings access to read, admin to change).

### Changed

- **One UMBFY section with a side navigation**, like Settings: Dashboard, a group per package that can be folded, and
  Account. Content Studio and Environment Manager no longer have their own item in the top bar, and the pages of Content
  Guard and Property Rules no longer stand as tabs in Content and Settings. People see only the packages their
  user group may open; user groups do not change. Old addresses lead to the new ones.
- Someone who may open Content or Settings but neither the Hub, Content Studio nor Environment Manager has no UMBFY item
  and keeps those tabs.

- **All pages in the section have one layout** (docs/packages/Hub/PAGE-LAYOUT.md): title, one line of text, actions on the
  right, the same width. The logo stands once, above the side navigation; "Powered by UMBFY" and "UMBFY" in titles are gone.
- A package opens as its own page with Back at the top. Its empty Health tab and the Help box on the Dashboard, which
  repeated the side navigation, are gone.
- The side navigation scrolls to the page that is open.

### Fixed

- Configuration: each setting's label is now the field's own accessible label instead of a wrapping `<label>`.
  Number fields no longer cut a value down to a number: `12abc` used to be saved as 12 and `1.5` as 1. Only a whole
  number is saved as a number now.
- **A portal outage no longer turns licensed sites into unlicensed ones.** An error answer from the portal was read as "no
  licences". The last licence now stays for the offline window (72 hours by default), as documented.
- **Adding the UMBFY section at the first start no longer waits for minutes on SQLite** when Umbraco writes at the same
  moment.

## 1.0.0

Every UMBFY package (Collaboration, Content Guard, Environment Manager, Media Order, Starter Kit) now depends on Hub,
so installing any of them installs Hub.

### Changed

- **A cleaner UMBFY section.** **Dashboard** (was Overview): health / updates / account tiles, a **Needs attention**
  list (errors, warnings, security and other updates, licence problems, connecting the account) and one compact table
  of the installed packages, with the account card and help links beside it. The old Overview repeated the Packages
  cards. **Packages** cards show status, updates in words and licence (when there is one) with one documentation link.
  **Settings** (was Configuration) marks which packages have settings and holds **About this installation**; the
  separate About view is gone. **Support** explains each action.
- No raw timestamps or status codes: "Checked 5 minutes ago", "Update to 1.2.0", "Not checked" (before the account is
  connected). The section toolbar shows the UMBFY mark in the theme's colours instead of a black logo box, and the
  page headers no longer repeat it. Packages without an icon get an initials tile.
- Package descriptions in the Hub are short and current (Hub, Media Order, Starter Kit, Environment Manager).
- No API or contract change.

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
