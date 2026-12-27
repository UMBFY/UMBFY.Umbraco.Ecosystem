# Starter Kit browser QA pipeline

Twenty Playwright suites that drive a real Umbraco host: the website a visitor sees, the backoffice an
editor works in, and the acceptance pass that must produce a result for every component the registry
advertises. It is the Phase 4 pipeline of the V1 plan and the evidence behind the release gates.

Everything lives in `tests/qa`:

| Path | What |
| --- | --- |
| `playwright.config.mjs` | Projects, budgets, screenshot policy |
| `lib/backoffice.mjs` | Sign-in, Management API client, the website under test |
| `lib/site.mjs` | Front-end page opener (console errors are failures), showcase paths |
| `lib/acceptance.mjs` | The registry-driven case list and the acceptance report |
| `suites/00-setup.spec.mjs` … `20-interactive-a11y.spec.mjs` | The suites |
| `baselines/` | Screenshot baselines, one file per page per project |

## Running it

```bash
UMBFY_BO_USER=admin@local.test UMBFY_BO_PASSWORD='…' npm run qa:starter-kit
```

```bash
UMBFY_BO_USER=admin@local.test UMBFY_BO_PASSWORD='…' npm run qa:starter-kit:critical
```

Two addresses, because a Starter Kit website answers on its own host name while the backoffice answers on
the host the application listens on:

| Variable | Default | Meaning |
| --- | --- | --- |
| `UMBFY_QA_SITE` | `https://qa-blank.test:44372` | Front end of the website under test |
| `UMBFY_QA_BACKOFFICE` | `https://localhost:44372` | Backoffice origin |
| `UMBFY_BO_USER` / `UMBFY_BO_PASSWORD` | none | Backoffice administrator; the suites refuse to run without them |
| `UMBFY_QA_BROWSERS` | `chromium,firefox,webkit` | The engines this machine has. A machine with Chromium alone sets `chromium`, and the Firefox and WebKit projects are left out of the run rather than failing on a missing browser |
| `UMBFY_QA_ALLOW_SITE` | none | The name or home key of the website the run may empty, when it is not a website the run created (see below) |

### The one destructive step

`00-setup` removes the Component Showcase from the website under test and installs it again, so the run
tests the generator's current output rather than whatever an earlier run left behind. That deletes content,
so it is guarded: a website **this run created** is its own to empty, and any other website is refused
unless `UMBFY_QA_ALLOW_SITE` names that exact website. On a clean host the pipeline creates "QA Blank"
(the Blank starter site in its own look, which is what the visual baselines show) for itself and needs nothing. On a development host that already carries a website, name it:

```bash
UMBFY_QA_ALLOW_SITE='QA Blank' npm run qa:starter-kit
```

Nothing of the customer's is deleted even then: the installer keeps any demonstration page their own pages
sit under, and any demonstration image still used elsewhere.

Credentials come from the environment only. They are never written to a file in the repository, never
printed, and the CI script scrubs the run's password from every artifact it uploads. The sign-in helper
waits for authenticated navigation and Management API traffic before releasing the login form. If sign-in
fails, it clears the remaining password field before Playwright captures evidence. The setup project checks
both paths with a deterministic login surrogate, then authenticates against the real host as before.
The Maps and Safe Embed suite discovers its published URLs in one authenticated context per project, so
its rendering and sandbox assertions run as anonymous visitors without repeated sign-ins.

On a development machine the website's host name has to resolve:

```bash
grep -q qa-blank /etc/hosts || echo "127.0.0.1 qa-blank.test" | sudo tee -a /etc/hosts
```

## Projects

| Project | Why |
| --- | --- |
| `setup` | Creates the website if the host has none, then reinstalls the Component Showcase so the run tests the generator's current output |
| `desktop-1440`, `tablet-768`, `phone-390` | Every suite, at the three widths acceptance is measured at |
| `firefox-critical`, `webkit-critical` | The `@critical` journeys only, and only when `UMBFY_QA_BROWSERS` includes them. CI installs all three engines, so they run there |

## The suites

| Suite | What it proves |
| --- | --- |
| 00 setup | A website exists and carries a freshly generated showcase, installed without warnings |
| 01 smoke | The website answers, renders Starter Kit markup, and an administrator can sign in and get a token |
| 02 schema | The installed schema matches the installed package; every property editor is known to the server |
| 03 showcase lifecycle | A second install creates nothing; the pages answer; nothing is left in search or either sitemap |
| 04 component render | The acceptance pass: every registered component and variant gets PASS, FAIL or SKIPPED with a reason |
| 05 design system | Each design-system page renders from the theme; button styles differ; dark bands carry light text; every styled tag appears |
| 06 backoffice | The dashboards load inside Umbraco; the visual pickers are bound to the Visual Choice editor with their own pictures |
| 07 block grid | A page opens in the Block Grid with blocks an editor can name |
| 08 editing round trip | A saved value reaches the published page, and the page is left as it was |
| 09 navigation | Header, menu, breadcrumbs and footer on every page; the menu takes keyboard focus |
| 10 forms | The contact page and the footer sign-up carry labelled fields, an anti-forgery token and real validation |
| 11 SEO | Title, description, canonical and valid structured data; demo pages noindex and out of the sitemap; robots.txt points at it |
| 12 accessibility | One H1 per page, no skipped heading levels, every image named, a main landmark, motion that stops under `prefers-reduced-motion` |
| 13 responsive | Nothing scrolls sideways and the menu stays reachable at each width |
| 14 performance | A request, stylesheet and script budget, no render-blocking script, a cacheable theme file |
| 15 visual regression | Screenshot baselines for the home page, the showcase index and every design-system page |
| 16 first run (#267) | The Getting Started checklist against the real setup status, the Help answers, the one place the showcase is installed and removed from, every registered dashboard, and a checklist step landing on the node it names |
| 17 maps and embeds (#271, #272) | Nothing reaches a map or embed provider before the visitor asks; every frame is titled, lazy, referrer-safe and sandboxed; HTML Embed's `srcdoc` frame withholds `allow-same-origin`; no editor content becomes inline script, an event handler or a `javascript:` link |
| 18 phone menu and dock (#270) | The burger opens a modal drawer that keeps Tab inside it, Escape closes it and focus returns to the button that opened it; the page behind does not scroll; the bottom dock is written through `headerDesign` and put back, reads the website's own menu, labels fit side by side at 390px, and its Menu entry drives the same panel |
| 19 endpoint security (#268) | Nothing signs in: every management route of this package answers 401, the theme asset store refuses five traversal attempts, the stylesheet is immutable and `nosniff`, a form post with no anti-forgery token is refused, and the Instagram OAuth callback refuses a state it did not issue |
| 20 keyboard and ARIA (#268) | Tabs (roving tabindex, arrows, Home/End, one visible panel), the accordion from the keyboard, the carousel's named controls moving the track, and the lightbox opening on Enter, trapping focus, moving on the arrows and returning focus on Escape. A pattern no showcase page demonstrates fails the run |

## The acceptance report

`04-component-render` asks the host for `umbfy/starter-kit/components/catalog`, keeps the registered items,
finds each component's showcase page by the name the catalogue gives it, and writes a row per component and
per variant to `artifacts/starter-kit/qa/acceptance.json`:

```json
{ "totals": { "pass": 0, "fail": 0, "skipped": 0, "blocked": 0 }, "rows": [ … ] }
```

Four results, and every case carries one: **PASS** proven in the browser, **FAIL** proven broken,
**SKIPPED** not exercised with the reason, **BLOCKED** impossible to run here with the reason (no baseline
for this platform, no such browser). The totals belong to the run that produced them; read them from the
artifact rather than from this page.

A variant passes only when an element on the page **is** that component rendered in that variant —
`.umbfy-component--<component>.umbfy-component--variant-<variant>`. Matching the variant's id anywhere in
the HTML, as this suite first did, passed on a heading or a data attribute that merely named it, so a
variant that never rendered could be reported as covered.

Pages are found by the URL Umbraco publishes for them, asked for through the Management API, never by
slugging a name: Umbraco writes "Content + Media" as `content-plus-media`, and a slug rule in the test would
only test itself. A case is never dropped. A component with no page of its own — site chrome, which the header and footer
demonstrate — is a SKIPPED row that says so, **and so is every variant it declares**: a component with no
page is not a component with no variants. A variant the component's settings cannot store is a SKIPPED row
that says that. A page that answers but renders nothing is a FAIL.

## Screenshots

Baselines live in `tests/qa/baselines`, one file per page per project **per operating system**: Playwright
names them `<page>-<project>-<platform>.png`, because the same page rasterises different pixels on Linux and
on Windows and comparing across them would fail on font rendering alone. Only the Linux set is committed so
far, so on another platform — the Windows runner included — `15-visual-regression` reports each page as
BLOCKED, with the command that creates its baseline, rather than failing on an absence or inventing one.

The Blank starter site uses the visitor's system font, which is another font on every machine. For the pictures
the suite sets the theme's font tokens to Inter, from the `@fontsource-variable/inter` development dependency.
Without that, lines wrap elsewhere and every page gets another height.

A changed screenshot fails the run. A baseline is written only when a person passes `--update-snapshots`
after looking at the diff, and commits it. CI writes none at all, not even a missing one: a baseline created
by the run it is meant to check proves nothing. To add the Windows set, run the pipeline on that machine
with `--update-snapshots`, look at every file it writes, and commit them.

## On CI

`.github/workflows/starter-kit-qa.yml` runs on a pull request that touches the package, the suites or the
pipeline, on every push to `develop` that touches the package or the suites, nightly at 02:19 UTC, and on
demand with a channel and an optional `--grep`. It dispatches `reusable-self-hosted-starter-kit-qa.yml`, which runs
`scripts/ci/Invoke-StarterKitQa.ps1` on GitHub-hosted `ubuntu-latest` (since 24 December 2026; before, the
self-hosted `[self-hosted, Windows, umbfy-ci]` runner). Its setup step currently times out on every platform;
RELEASE-GATES section 26 has the cause.
`-SkipBrowserInstall` runs it on a machine whose Playwright browsers are already installed. Each job publishes its own host, with its own SQLite
database, its own free TCP port and its own workspace, so parallel jobs do not collide. The runner is a fresh
image per job, so a fork's pull request runs too, with a read-only token and no secrets. One QA run at a time
is allowed per branch and channel. The job installs all three browser engines,
so the `@critical` projects actually run there. The evidence artifact carries the acceptance
report, the HTML report, the JSON results and the failure screenshots, with the run's password scrubbed out.

## Known dev-host behaviour

Removing forty-odd pages and installing them again in the same minute leaves Umbraco rebuilding its caches.
On SQLite — a development host, never production — the second write can find the database locked, so the
setup project waits for the removal to settle and retries once, recording that it did. Production hosts run
SQL Server and do not show it.

A dev host whose connection string still carries `Cache=Shared` makes this much worse: the install after a
removal fails outright with "database is locked". Umbraco strips the setting and warns about it on every
start; take it out of the connection string and the setup project finishes in seconds instead.

Measured on 2026-12-22, which corrected two things this page used to say. Removing a 44-page showcase takes
**4.3 seconds**, so the Remove action is not what the pipeline's 600-second timeout was waiting on. What
waits is a long write: the install creates and publishes forty-odd pages in one scope, and at scope exit
Umbraco's relation tracking waits out SQLite's busy timeout and fails with "database is locked" if any other
connection is busy with the database — a backoffice tab left open is enough. The same install with nothing
else touching the database succeeds.

And such a failure is **not** a clean no-op, as this page claimed. Pages are published through the content
service, which commits as it goes, so the run that reported "could not be installed" had written and
published all forty-four: the next install found them all and returned in half a second with nothing to do.
The failure now says how many demonstration pages are standing and what to do with them — run the install
again, which is idempotent, or remove the showcase.

This limit is SQLite's, and it is left as it is rather than engineered around: production runs SQL Server,
where one writer does not block the others, and splitting the install's scope would trade a clear failure
for a half-installed website.

## What this pipeline found

Three defects, each fixed in the same branch:

- Pages published by package code were unreachable. `IContentService.Publish` does not write the routing
  table `IDocumentUrlService` owns, and writing the rows is only half of it: the router answers from a cache
  of them. The installer, the starter-site importer and the site cloner now register the segments and
  refresh the branch, **after** the write scope has closed — asked for inside it, the branch walk waits on the
  write lock the scope still holds and the operation never finishes.
- The typography specimen emitted a second `<h1>`, so the page that demonstrates good markup had two.
- The navigation and responsive assertions originally matched the hidden half of the header; the theme hides
  one of the two at each width.
