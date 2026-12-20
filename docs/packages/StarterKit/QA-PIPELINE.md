# Starter Kit browser QA pipeline

Fifteen Playwright suites that drive a real Umbraco host: the website a visitor sees, the backoffice an
editor works in, and the acceptance pass that must produce a result for every component the registry
advertises. It is the Phase 4 pipeline of the V1 plan and the evidence behind the release gates.

Everything lives in `tests/qa`:

| Path | What |
| --- | --- |
| `playwright.config.mjs` | Projects, budgets, screenshot policy |
| `lib/backoffice.mjs` | Sign-in, Management API client, the website under test |
| `lib/site.mjs` | Front-end page opener (console errors are failures), showcase paths |
| `lib/acceptance.mjs` | The registry-driven case list and the acceptance report |
| `suites/00-setup.spec.mjs` … `15-visual-regression.spec.mjs` | The suites |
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

Credentials come from the environment only. They are never written to a file in the repository, never
printed, and the CI script scrubs the run's password from every artifact it uploads.

On a development machine the website's host name has to resolve:

```bash
grep -q qa-blank /etc/hosts || echo "127.0.0.1 qa-blank.test" | sudo tee -a /etc/hosts
```

## Projects

| Project | Why |
| --- | --- |
| `setup` | Creates the website if the host has none, then reinstalls the Component Showcase so the run tests the generator's current output |
| `desktop-1440`, `tablet-768`, `phone-390` | Every suite, at the three widths acceptance is measured at |
| `firefox-critical`, `webkit-critical` | The `@critical` journeys only. A browser that is not installed is reported as skipped with its reason, never counted as a pass |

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

## The acceptance report

`04-component-render` asks the host for `umbfy/starter-kit/components/catalog`, keeps the registered items,
finds each component's showcase page by the name the catalogue gives it, and writes a row per component and
per variant to `artifacts/starter-kit/qa/acceptance.json`:

```json
{ "totals": { "pass": 549, "fail": 0, "skipped": 39 }, "rows": [ … ] }
```

That is 183 pass and 13 reported-not-exercised per viewport, three viewports: 29 component pages and 154
variants pass, the seven site-chrome components and the six Columns variants the schema cannot store are
reported.

Pages are found by the URL Umbraco publishes for them, asked for through the Management API, never by
slugging a name: Umbraco writes "Content + Media" as `content-plus-media`, and a slug rule in the test would
only test itself. A case is never dropped. A component with no page of its own — site chrome, which the header and footer
demonstrate — is a SKIPPED row that says so, and a variant the component's settings cannot store is a
SKIPPED row that says that. A page that answers but renders nothing is a FAIL.

## Screenshots

Baselines live in `tests/qa/baselines`, one file per page per project. A changed screenshot fails the run.
A baseline is rewritten only when a person passes `--update-snapshots` after looking at the diff; CI never
passes that flag, so a changed screenshot can never be approved by the pipeline itself. The first run on a
new machine writes the missing baselines and fails, by design: commit them, then run again.

## On CI

`.github/workflows/starter-kit-qa.yml` dispatches `reusable-self-hosted-starter-kit-qa.yml`, which runs
`scripts/ci/Invoke-StarterKitQa.ps1` on `[self-hosted, Windows, umbfy-ci]`. Each job publishes its own host,
with its own SQLite database, its own free TCP port and its own workspace, so parallel jobs do not collide.
A pull request from a fork never runs on the persistent runner. The evidence artifact carries the acceptance
report, the HTML report, the JSON results and the failure screenshots, with the run's password scrubbed out.

## Known dev-host behaviour

Removing forty-odd pages and installing them again in the same minute leaves Umbraco rebuilding its caches.
On SQLite — a development host, never production — the second write can find the database locked, so the
setup project waits for the removal to settle and retries once, recording that it did. Production hosts run
SQL Server and do not show it.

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
