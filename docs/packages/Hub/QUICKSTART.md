# UMBFY Hub — quick start

The shared **UMBFY** home in the Umbraco backoffice. Every UMBFY package registers itself here, so Hub is where you
see what is installed, what needs attention, what has an update, and the state of your UMBFY account.

You rarely install Hub on purpose: every UMBFY package depends on it, so installing any one of them installs Hub.

| | |
| --- | --- |
| NuGet | `UMBFY.Umbraco.Hub` |
| Umbraco | 17.x and 18.x (`[17.0.0,19.0.0)`) |
| Needs | `UMBFY.Umbraco.Shared` `[1.1.0,2.0.0)` |
| Backoffice | the **UMBFY** section |
| Assets | `/App_Plugins/UMBFY.Hub/` |

## 1. Install

```bash
dotnet add package UMBFY.Umbraco.Hub
```

Restart the site. No Node.js, no build step — the package ships compiled assets.

## 2. Give your editors access to the section

**This is the step people miss.** A new Umbraco section is not visible until it is granted to a user group:

**Users → Groups →** pick a group **→ Sections →** tick **UMBFY → Save**.

Until then the UMBFY section is invisible, even to the user who installed the package. Administrators usually have it
already; editor groups do not.

## 3. What you get

| View | Use it for |
| --- | --- |
| **Dashboard** | Start here. Health, updates and account tiles, a **Needs attention** list (errors, warnings, available updates, licence problems, account not connected) and every installed UMBFY package in one table. |
| **Packages** | One card per package: status, version, whether an update is available, licence state, and a link to its documentation. Problems sort to the top. |
| **Settings** | Packages that have settings, each with **Open settings**; plus **About this installation** (Hub version, package count, account, installation id). |
| **Support** | Report a bug, request a feature or send feedback — with your previous submissions listed. |

Times read as "Checked 5 minutes ago" rather than raw timestamps. "Not checked" means the account is not connected yet.

## 4. Connect your UMBFY account (optional)

**Dashboard → Connect UMBFY Account.** Until you connect, nothing is sent anywhere and every free capability keeps
working — Hub simply cannot tell you about updates or licences. Connecting enables licence sync, update checks and
support history.

## 5. Settings worth knowing

All optional. Defaults are safe for production.

```json
{
  "UMBFY": {
    "Hub": {
      "Branding": { "Enabled": false },
      "PublicReports": { "Enabled": true },
      "UsageStatistics": { "Allowed": true }
    }
  }
}
```

**`Branding.Enabled`** (default `false`) — puts the UMBFY logo and banner on the Umbraco **login screen**, and the logo in
the backoffice header and on the install, upgrade and error screens. Off by default so installing a package never rebrands a site on its own. It fills only the
`Umbraco:CMS:Content` image settings still at Umbraco's default, so a client's own logo always wins:

```json
{ "Umbraco": { "CMS": { "Content": { "BackOfficeLogo": "../media/client/logo-white.svg" } } } }
```

> On a client site, think before enabling this: the login screen is a public, unauthenticated page, so your supplier's
> mark appears to anyone who can reach `/umbraco`.

**`PublicReports.Enabled`** (default `true`) — on a site that is *not* connected, lets an editor tick
*Also send this report to UMBFY* on a single support report. Off per report by default. No domain, credentials or
content is sent. Set `false` to hide the option entirely.

**`UsageStatistics.Allowed`** (default `true`) — whether the *option* exists. Statistics are **off** until an
administrator opts in; Settings shows the exact JSON that would be sent. Set `false` to remove the option.

Environment-variable form works too: `UMBFY__Hub__Branding__Enabled=true`.

## Common problems

| Symptom | Cause |
| --- | --- |
| No **UMBFY** section | The section is not granted to your user group — see step 2. |
| Everything says "Not checked" | The UMBFY account is not connected. Expected; free features are unaffected. |
| A package is missing from the list | It did not register. Check the site started cleanly and that the package's own assembly loaded. |
| Removing packages leaves Hub behind | Hub is a dependency of the others. Uninstall `UMBFY.Umbraco.Hub` last. |

## Next

- Package reference: [`src/Extensions/Hub/README.md`](../../../src/Extensions/Hub/README.md)
- What changed: [`src/Extensions/Hub/CHANGELOG.md`](../../../src/Extensions/Hub/CHANGELOG.md)
