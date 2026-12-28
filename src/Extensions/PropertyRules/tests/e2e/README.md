# Property Rules browser verification

Playwright specs that drive a **running** Umbraco backoffice and check that Property Rules
actually behaves in the editor, not only in unit tests. They are the evidence behind the
runtime claims in [`docs/packages/PropertyRules/STATUS.md`](../../../../../docs/packages/PropertyRules/STATUS.md).

The suite does not start a host. Start one yourself, on either channel, and point the suite
at it.

```bash
dotnet run --project src/Platform/UMBFY.Umbraco.Web                        # Umbraco 18
dotnet run --project src/Platform/UMBFY.Umbraco.Web -p:UmbracoChannel=17   # Umbraco 17
```

`@playwright/test` and `axe-core` are declared here and also resolve from the repository's
own `node_modules`, so in a working checkout there is usually nothing to install. Otherwise:

```bash
npm install
```

```bash
cd src/Extensions/PropertyRules/tests/e2e

export UMBFY_PROPERTY_RULES_BASE_URL=https://localhost:44372
export UMBFY_QA_EMAIL=...        # the host's unattended admin
export UMBFY_QA_PASSWORD=...
npx playwright test
```

If the machine already has a Chromium that Playwright's own download step did not place —
as this repository's container does — point the suite at it instead of downloading a second
one:

```bash
export UMBFY_PLAYWRIGHT_CHROMIUM=/opt/pw-browsers/chromium
```

Credentials come from the environment and are never written to a file, a screenshot name or
the console. The suite carries none of its own and refuses to run without them.

## What each spec covers

| Spec | What it proves |
| --- | --- |
| `01-management-api` | Provisions the acceptance scenario; per-property operator lists; validation refuses a hidden-and-required rule; runtime feed; no diagnostics; an unauthenticated call gets 401 |
| `02-standard-editing` | A property appears and disappears as the condition changes, with no reload, and a typed value survives being hidden |
| `03-publish-enforcement` | Publishing is refused server-side when a conditionally required property is empty, allowed once filled, not refused when the condition does not match, and draft saving still works |
| `04-blocks` | Block List, Block Grid, a block nested inside another block (two workspaces mounted at once, the outer untouched), and a block's settings element type |
| `05-management-ui` | The Property Rules tab, the Settings dashboard, no raw localization keys on screen, and each culture resolving on its own in split view |
| `06-accessibility` | axe-core at WCAG 2.1 AA, scoped to this package's own elements; keyboard reachability; status given in words, not by colour alone |

## Notes on how it is written

Two things here are not obvious, and both are explained in `helpers/backoffice.ts`:

- Umbraco keeps the backoffice access token **in memory**, so the suite captures the
  Authorization header the backoffice already sends rather than minting a second credential.
- Every property is rendered inside an **open shadow root**, so `document.querySelectorAll`
  finds nothing. The helpers walk shadow roots.

The accessibility scan is filtered to findings whose target path names one of this package's
elements. A violation in Umbraco's own chrome is not this package's to fix, and counting it
here would make the result meaningless; each scan also asserts that the surface under test
was actually on the page, so an empty result cannot come from having scanned nothing.

Everything the suite creates is namespaced under fixed `0a1e…` identifiers and is upserted,
so it can be run repeatedly against the same host without piling up duplicate schema. It
edits one content node, so the specs run serially.
