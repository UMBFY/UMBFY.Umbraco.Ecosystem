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
- Every UMBFY package (Collaboration, Content Guard, Environment Manager, Media Order, Starter Kit) depends on Hub
  (`[1.0.0,2.0.0)`), so installing any of them installs Hub. Remove `UMBFY.Umbraco.Hub` last if you uninstall them all.

## Support / Feedback

Bugs, suggestions, and compatibility reports:

- https://github.com/UMBFY/UMBFY-Packages/issues
