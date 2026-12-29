# UMBFY Hub for Umbraco

Shared Umbraco backoffice home for installed UMBFY packages.

- NuGet: `UMBFY.Umbraco.Hub`
- Alias prefix: `UMBFY.Hub.`
- Static assets: `/App_Plugins/UMBFY.Hub/`
- Section: **UMBFY** (assign the section to user groups in Users)

UMBFY Hub discovers packages through the shared `IUmbfyPackage` registry. It never hard-codes sibling package names.

## The UMBFY section

| View | What it shows |
| --- | --- |
| **Dashboard** | Three tiles (packages and their health, updates, UMBFY account); **Needs attention** (errors and warnings, security and other updates, licence problems, connecting the account; "Everything looks good" when empty); the installed packages as one table (version, status, updates, licence when any, settings and documentation links; a name opens the package's details); the account card (Connect UMBFY Account, portal links, Hub version) and help links. |
| **Packages** | One card per package: status, version, updates in words ("Up to date", "Update to 1.2.0", "Not checked"), licence when there is one, details and documentation. Problems sort first; the Hub itself last. |
| **Settings** | Packages that have settings first (**Open settings**), the rest marked "No settings"; **About this installation** (Hub version, package count, account, installation id). |
| **Support** | Report an issue, request a feature, send feedback, and your submissions, each with a short explanation. |

Dates are shown as "Checked 5 minutes ago", never as raw timestamps. Packages without an icon get an initials tile.

## The header app

The UMBFY mark in the backoffice header shows how many things need a person: security and critical updates, upgrades
that need manual changes (breaking releases), package problems and licence problems. Its popover lists them, each with
a link into the UMBFY section. The same rules make the dashboard's "Needs attention" list (`attentionItems` in
`Client/src/api/dashboard.ts`), so the two never disagree. Data comes from `umbfy/hub/notifications`, which reads only
the Hub's caches. Only users with the UMBFY section see the button.

## Connecting the UMBFY account

**Connect account** (Dashboard or Licences) works without configuration. The first press registers the site with
UMBFY, then opens the portal, where the customer confirms the connection. Until an administrator presses it, the Hub
registers nothing and syncs nothing. Pressing it sends the site's address, the environment name and the Umbraco, Hub
and UMBFY package versions; from then on the Hub also syncs licences, updates, installed versions, reports and ratings.
The credential is kept in `umbraco/Data/UMBFY.Hub/ecosystem-install.json`; keep that folder out of deployments.

The server needs outbound HTTPS to `api.umbfy.com`. Everything below is optional:

| Setting (`UMBFY:Ecosystem`) | Default | |
| --- | --- | --- |
| `Enabled` | `true` | `false` removes the button and all platform traffic of this link. |
| `BaseUrl` | `https://api.umbfy.com/` | https only. |
| `PublicPortalBaseUrl` | `https://portal.umbfy.com/` | Portal links in the Hub. No default when `BaseUrl` is another API. |

Load-balanced sites: the credential file is per server, so servers without a shared `umbraco/Data` do not see it.

## Reports from sites that are not connected

A site that never connects to UMBFY keeps its bug reports and suggestions on its own server. On **Support › Report
issue / Request feature / Send feedback** the editor can tick **Also send this report to UMBFY** for that one report
(off by default). What is sent: the title and text, the package and its version, the Umbraco, Hub and UMBFY package
versions, sanitised diagnostics only if the editor included them, and a reply e-mail only if the editor typed one
(it is not stored on the site). No domain, no credentials, no content. One attempt, no background retries; if UMBFY
can't be reached the report stays on the site with the reason. Connected sites never use this route (every report
already syncs).

| Setting (`UMBFY:Hub:PublicReports`) | Default | |
| --- | --- | --- |
| `Enabled` | `true` | `false` hides the option; nothing is ever sent. |
| `Endpoint` | `https://api.umbfy.com/` | https only. |
| `TimeoutSeconds` | `15` | 1–60. |

## Versioning

Hub `1.x` stays compatible with UMBFY packages `1.x` that use the Shared `IUmbfyPackage` / `IUmbfyPackageConfigurationProvider` contracts. Packages reference Shared for registry participation and install Hub as a NuGet dependency. Additive Hub UI and new package capabilities remain minor; breaking Shared contracts or Hub shell APIs require a major version.

## Dependencies

- Requires `UMBFY.Umbraco.Shared` (`[1.1.0,2.0.0)`).
- Every UMBFY package (Collaboration, Content Guard, Site Transfer, Media Order, Starter Kit) depends on Hub
  (`[1.0.0,2.0.0)`), so installing any of them installs Hub. Remove `UMBFY.Umbraco.Hub` last if you uninstall them all.

## Backoffice branding

Puts the UMBFY logo on the Umbraco login screen (with the UMBFY banner), in the backoffice header and on the install,
upgrade and error screens. Off by default,
so installing a UMBFY package never rebrands a site on its own:

```json
"UMBFY": { "Hub": { "Branding": { "Enabled": true } } }
```

or the environment variable `UMBFY__Hub__Branding__Enabled=true`. Works on Umbraco 17 and 18.

**The Starter Kit turns it on.** A site with `UMBFY.Umbraco.StarterKit` gets `Enabled = true` as its lowest-priority
configuration value, so it shows the UMBFY login screen and header logo out of the box. Setting the key to `false`
in the site's own configuration turns it off again.

It sets Umbraco's own `Umbraco:CMS:Content` images (`LoginBackgroundImage`, `LoginLogoImage`,
`LoginLogoImageAlternative`, `BackOfficeLogo`, `BackOfficeLogoAlternative`), but only those still at Umbraco's default.
Any value the site sets itself wins, so a client site can keep its own logo and still use the UMBFY banner:

```json
"Umbraco": { "CMS": { "Content": { "BackOfficeLogo": "../media/client/logo-white.svg" } } }
```

`BackOfficeLogoAlternative` is what the install, upgrade and error screens show, on a dark picture and at the image's
own size: use a light logo of about 60 px high there.

Umbraco resolves these paths relative to `/umbraco/` in the web root. The UMBFY images ship in the Hub's
`wwwroot/umbraco/umbfy-hub/branding/`, so their values (`umbfy-hub/branding/…`) work under `dotnet run` and in a
published site alike. A `../` value works for a file in the site's own `wwwroot` (such as `../media/…`), but not for
a file a package ships: under `dotnet run` those come from the static web assets manifest, which does not resolve `..`.

When enabled, the Hub also adds a small public script to the login page (and only then; it shows in Packages ›
Installed as "UMBFY Hub (login screen branding)") that sets Umbraco's supported `--umb-login-*` CSS custom properties:
no decorative curves over the banner, white background, UMBFY navy heading and button, smaller heading. A value the
site already sets for any of these properties is kept.

## Anonymous usage statistics

Off until an administrator opts in. The Dashboard asks once (**Help improve UMBFY**); the answer can be changed any
time in **Settings › Anonymous usage statistics**, which also shows the exact JSON that is sent.

When enabled, the site sends at most one report every 7 days to `POST https://api.umbfy.com/api/v1/public/usage`:

```json
{ "anonymousId": "random GUID", "umbracoVersion": "17.2.0", "hubVersion": "1.0.0",
  "environment": "Production", "packages": [{ "packageId": "UMBFY.Umbraco.Hub", "version": "1.0.0" }] }
```

The id is a random GUID created on opt-in and used for nothing else. No domain, URL, IP-derived data, user, content,
licence key or account id is sent. Consent is stored in Umbraco's key/value store (shared by every server of a load
balanced site); only the single or scheduling-publisher server sends. A failed send is not retried until the next check.

```json
"UMBFY": { "Hub": { "UsageStatistics": { "Allowed": true, "IntervalDays": 7 } } }
```

`Allowed: false` removes the option completely (nothing can be enabled from the backoffice).

## Support / Feedback

Bugs, suggestions, and compatibility reports:

- https://github.com/UMBFY/UMBFY-Packages/issues
