# Starter Kit V1 release gates: measured evidence

Evidence for the V1 release gates ([#268](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/issues/268) security,
accessibility, SEO and performance; [#265](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/issues/265)
release-candidate audit). Every figure here was produced by a command recorded next to it, so it can be re-run
and disagreed with. A gate with no measurement says so; nothing is marked passed on inference.

## 0. Gate register

Every gate that has to pass before `UMBFY.Umbraco.StarterKit` is published, with the result last recorded on
`feature/starterkit-v1-final-qa` (`b66ec8a5`, package `0.104.0`). A gate is VERIFIED only when the command next to
it was executed and its evidence exists. All results are **local runs** in the development container unless the row
says GitHub CI. Sections 1–5 hold the measurements.

| # | Gate | Command | Status |
| --- | --- | --- | --- |
| 1 | Package tests, Umbraco 18 | `dotnet test src/Extensions/StarterKit/tests/UMBFY.Umbraco.StarterKit.Tests` | VERIFIED — 2229 passed (2026-12-22, `b66ec8a5`) |
| 2 | Package tests, Umbraco 17 | `… -p:UmbracoChannel=17` | VERIFIED — 2229 passed (2026-12-22, `b66ec8a5`) |
| 3 | Architecture boundaries (ADR-0002) | `dotnet test tests/UMBFY.Umbraco.Architecture.Tests` | VERIFIED — 82 passed (2026-12-22, `b66ec8a5`) |
| 4 | Client bundle builds | `npm run build` in `…/StarterKit/Client` | VERIFIED — 2026-12-22 |
| 5 | Repo verify sweep | `scripts/verify.sh` | PARTIAL — every Starter Kit, architecture, hygiene and client check passed; 16 `SqlServerPersistenceTests` fail for want of a SQL Server instance in this container (section 8) |
| 6 | Dependency security | section 1 | VERIFIED — nothing attributable to this package; `Microsoft.Bcl.Cryptography` pin required |
| 6a | Advisory attribution, both channels | `scripts/Validate-StarterKitAdvisories.ps1` | VERIFIED — 4/4; the Starter Kit adds no advisory, and the documented pin leaves 0 (section 10) |
| 7 | Accessibility, SEO, performance, showcase indexing | section 2 | VERIFIED — 2026-12-21: 7 pages, 0 failures; re-measured 2026-12-22 on `8e0535ce`, 49/49 (section 16) |
| 8 | Clean-host install, both channels | `scripts/Validate-StarterKitCmsInstall.ps1 -UmbracoMajor Both` | VERIFIED — 4/4 scenarios, re-measured on `b66ec8a5` |
| 8a | Fresh install with Shared and Hub from nuget.org, first website, restart, both channels | `scripts/Validate-StarterKitFreshInstall.ps1 -Channel <18\|17> -DependenciesFromNuGetOrg` | VERIFIED 2026-12-24 on the 0.105.0 nupkg packed from `main` (`104d1b7e`): 6/6 steps on each channel (section 23) |
| 9 | Artifact integrity (16 checks) | `scripts/Validate-StarterKitArtifactIntegrity.ps1` | VERIFIED — 16/16, re-measured on `b66ec8a5` |
| 10 | Real-content upgrade and rollback, 18 and 17 | `scripts/Validate-StarterKitContentUpgrade.ps1 -Channel <18\|17> -FromNupkg …0.104.0.nupkg` | VERIFIED — 9/9 each channel, `0.104.0` → `0.105.0` on 2026-12-23: 25 properties added, none removed; a second, untouched website keeps all its content (52 documents, 196 values); its markup change is saved as evidence by the owner's rule ([UPGRADE-VALIDATION](UPGRADE-VALIDATION.md#last-run-01040--01050)). Earlier runs never compared two real websites |
| 11 | Package shape | `scripts/Validate-Package.ps1 -Name StarterKit` | VERIFIED — VALID on `b66ec8a5` |
| 11a | Listing and README a customer sees (#269) | `dotnet test … --filter ReleasePrepTests` | VERIFIED — 5/5 (section 11) |
| 12 | Release dependencies resolve on nuget.org | `scripts/Validate-ReleaseDependencies.ps1 -NupkgPath artifacts/packages/StarterKit/UMBFY.Umbraco.StarterKit.0.105.0.nupkg` | **VERIFIED 2026-12-24**: `RELEASE-DEPS OK`. Shared 1.1.0 and Hub 1.0.0 are on nuget.org (section 22) |
| 13 | Browser QA suites (20 suites, 3 viewports) | `scripts/ci/Invoke-StarterKitQa.ps1` (Windows CI) or `npx playwright test --config tests/qa/playwright.config.mjs` | VERIFIED on `b66ec8a5` — 227 of 232 passed on Umbraco 18, Chromium, three viewports; the five that failed were two measurement faults, not product defects, and both are now closed (section 19). The earlier figure stands for the cross-browser run: 160 passed, 0 failed; the first-run suite (#267) and the maps-and-embeds suite (#271, #272) each passed 16/16 (3 viewports) on Umbraco 18 and on 17 on 2026-12-21, and the phone-menu suite (#270) 15/15 on each channel |
| 14 | Visual regression baselines | suite `15-visual-regression` | VERIFIED on Linux on `b66ec8a5`: 22 of 24 checks match the committed baselines. The two that differ are the home page at desktop and phone, and the cause is now pinned: this host's website is named "My Website" where the baseline host's was named "QA Blank", and the longer name wraps the hero heading onto a second line, making the page 58px taller and shifting everything below it. No design change, so the baselines were left as they are (section 19). Windows baselines PENDING |
| 16 | Endpoint security probes (#268) | suite `19-endpoint-security` + `Sk268ApiSurfaceTests` | VERIFIED — 5/5 in the browser and 4/4 in the package tests (section 12) |
| 17 | Keyboard and ARIA on the interactive components (#268) | suite `20-interactive-a11y` | VERIFIED — 12/12 across three viewports on Umbraco 18 (section 13) |
| 18 | Anti-spam, asset versioning and no colour-scheme flash (#268) | suites `10-forms`, `14-performance` + `EnhancementLoaderTests` | VERIFIED 2026-12-24 on Umbraco 18: 7/7 browser checks across three viewports, 4/4 package tests (section 24) |
| 15 | Self-hosted CI run of 1–14 | `.github/workflows/starter-kit-qa.yml` | FAILED then fixed — see section 7; awaiting the next run |

## 1. Dependency security

**Gate:** no vulnerable package reaches a site because of this package.

### Method

```bash
# what a site actually has
UmbracoChannel=18 dotnet list src/Platform/UMBFY.Umbraco.Web/UMBFY.Umbraco.Web.csproj \
  package --vulnerable --include-transitive
UmbracoChannel=17 dotnet list src/Platform/UMBFY.Umbraco.Web/UMBFY.Umbraco.Web.csproj \
  package --vulnerable --include-transitive
```

```bash
# what the packed library declares, restored at the floor of its range
dotnet list src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/UMBFY.Umbraco.StarterKit.csproj \
  package --vulnerable --include-transitive
```

The floor matters because the package's range is `[17.0.0,19.0.0)` (ADR-0003) and the library restores the
lowest version that satisfies it, so this is the worst case a consumer can pin themselves to. To separate
Umbraco's graph from UMBFY's, the same audit was run on a bare consumer project that references **only** the
four `Umbraco.Cms.*` packages, at four versions.

### Result, measured 2026-12-20 on `feature/sk-theme-color-sets` @ `f2525e12`

| Graph | Vulnerable packages | Advisories |
| --- | --- | --- |
| Validation host, Umbraco 18.4.0 | **none** | 0 |
| Validation host, Umbraco 17.9.0 | **none** | 0 |
| Packed library at its range floor (Umbraco 17.0.0) | 7 | 32 |
| Bare consumer, Umbraco 17.0.0 | 5 | — |
| Bare consumer, Umbraco 17.5.0 | 3 | — |
| Bare consumer, Umbraco 17.9.0 | 1 | 1 |
| Bare consumer, Umbraco 18.4.0 | 1 | 1 |
| Bare consumer, Umbraco 18.4.0 + the `Microsoft.Bcl.Cryptography` pin | **none** | 0 |

**Nothing is attributable to this package.** It declares four dependencies, all `Umbraco.Cms.*`. Every advisory
arrives through Umbraco's own graph, traced from `obj/<channel>/project.assets.json`:

| Vulnerable package | Chain |
| --- | --- |
| `MailKit` 4.14.0 | `Umbraco.Cms.Infrastructure` → `MailKit` |
| `MimeKit` 4.14.0 | `Umbraco.Cms.Infrastructure` → `MailKit` → `MimeKit` |
| `System.Security.Cryptography.Pkcs` 8.0.1 | `MimeKit` → `Pkcs`, and `Crypto.Xml` → `Pkcs` |
| `System.Security.Cryptography.Xml` 8.0.0 | `Microsoft.AspNetCore.DataProtection` → `Crypto.Xml` |
| `MessagePack` 3.1.4 | `Umbraco.Cms.PublishedCache.HybridCache` → `MessagePack` |
| `Microsoft.Extensions.Identity.Core` 10.0.0 | `Umbraco.Cms.Core` → `Identity.Core` |
| `Microsoft.OpenApi` 2.3.0 | `Swashbuckle.AspNetCore.Swagger` → `Microsoft.OpenApi` |
| `Microsoft.Bcl.Cryptography` 10.0.2 | Umbraco 17.9.0 / 18.4.0, [GHSA-jhxf-6qff-p2jg](https://github.com/advisories/GHSA-jhxf-6qff-p2jg) |

### What this means for the release

- **Pass, with one documented host prerequisite.** A site on a current Umbraco patch needs
  `<PackageReference Include="Microsoft.Bcl.Cryptography" Version="10.0.16" />` of its own; with it, a bare
  consumer audits clean. This is in [README.md](./README.md#security-prerequisite-for-a-site-v1-issue-268) and
  the validation host already carries it.
- **No transitive pin is added to the packed package.** Pinning a transitive in a library forces that version on
  every consumer, including sites on a framework servicing level where the advisory does not apply. That is the
  host's decision, and ADR-0003 keeps the range wide deliberately.
- **The range floor stays 17.0.0, with a documented recommendation to run a current patch.** Raising the floor to
  17.9.0 would cut off sites the package otherwise supports; the measured table above is what a site owner needs
  to make that call. Raising it is an owner decision, not a defect.

## 2. Accessibility, SEO and performance

**Gate:** every page a kit produces passes WCAG 2.1 AA under axe-core, carries the SEO signals a site is judged
on, and loads fast with a stable layout.

### Method

The audit runs against real websites, imported through the Starter Sites dashboard exactly as an editor does it,
not against fixtures:

```bash
UMBFY_BO_USER=admin@local.test UMBFY_BO_PASSWORD='…' \
  node scripts/sk-audit-screenshots.mjs --base https://localhost:44372 --site-url "https://{host}:44372" \
  --out artifacts/sk-import --pages 1
```

```bash
npm i axe-core --no-save --prefix /tmp/gatesdeps     # axe-core is not a repository dependency
AXE_CORE_PATH=/tmp/gatesdeps/node_modules/axe-core/axe.min.js \
  node scripts/sk-release-gates.mjs --site https://<kit-host>:44372 --out artifacts/sk-gates --pages 4
```

[`scripts/sk-release-gates.mjs`](../../../scripts/sk-release-gates.mjs) walks the home page and the first four
pages of the main menu and, per page, records: axe-core 4.x violations for `wcag2a, wcag2aa, wcag21a, wcag21aa`;
title, meta description, canonical, `html lang`, viewport, `h1` count, heading-order gaps and image `alt`;
LCP, CLS, TTFB and load time from the browser's own Performance entries; transfer bytes and request counts by
type from the responses themselves; and `robots.txt` and `sitemap.xml`. It exits 1 on any serious or critical
violation, any missing SEO signal and any page that does not answer 200. Nothing is skipped to make it pass.

Two further release-blocking assertions enforce the Component Showcase rules: `sitemap.xml` must list **no**
`component-showcase` URL, and every page under `/component-showcase` must carry `noindex` in its robots meta.
Page discovery follows the site's own main menu, falling back to the home page's links, and matches links by
**hostname** rather than origin, because a site writes absolute URLs without the development port — an earlier run
that audited a single page was that filter silently matching nothing, so treat `discovery.found == 1` as a
discovery bug rather than a one-page site.

### Result, re-measured 2026-12-21 on `ff1c900a` (QA Blank site, Umbraco 18.4.0)

7 pages audited, **0 failures**: axe 0 violations per page, LCP 40–600 ms, CLS 0, 479–544 kB per page,
`robots.txt` 200, `sitemap.xml` 200 and **0 showcase URLs**, and the showcase pages served
`noindex, nofollow`. The home page carried title, description, canonical, `lang`, viewport, exactly one `h1` and
no image without an `alt`. Report: `artifacts/sk-gates/report.json`.

### Result, measured 2026-12-20 against the validation host (Umbraco 18.4.0, Development)

18 pages across the four content kits, after the two defects below were fixed:

| Kit | Pages | axe violations | Worst LCP | Worst CLS | Worst TTFB | Average page weight | robots.txt / sitemap.xml |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Agency Studio | 5 | **0** | 168 ms | **0** | 47 ms | 480 kB in ≤33 requests | 200 / 200 |
| Consultant &amp; Professional Services | 5 | **0** | 112 ms | **0** | 7 ms | 500 kB in ≤28 requests | 200 / 200 |
| Local Business | 5 | **0** | 160 ms | **0** | 75 ms | 479 kB in ≤24 requests | 200 / 200 |
| SaaS Product | 3 | **0** | 236 ms | **0** | 136 ms | 483 kB in ≤28 requests | 200 / 200 |

Every page carried a title, a meta description, a canonical link, `lang`, a viewport meta and exactly one `h1`,
with no heading-order gaps and no image without an `alt` attribute. axe reported at least 25 passing check
groups per page, so the zero is a real pass and not an audit that failed to run. Reports, including the per-page
figures and screenshots, are written to the `--out` directory.

### Two defects this gate found, and the fixes

1. **Countdown unit list (`listitem`, serious, WCAG 1.3.1).** The countdown's `<ul>` carried `role="timer"`,
   which replaces the list role, so its four unit `<li>` elements had no list parent. The timer role now sits on
   the countdown element itself and the `<ul>` stays a list. Held by `Sk093ListsTests`.
2. **Muted text on subtle surfaces (`color-contrast`, serious, WCAG 1.4.3).** Derived muted text was held to
   4.5:1 against the **page** only, so on a section using a subtle surface it measured 4.15:1, and on the
   highlighted testimonial card the author line kept the light-theme muted token over a dark card (2.49:1). The
   derivation now clears 4.5:1 against the page *and* both subtle surfaces, and the author line inherits the
   card's own foreground. Held by a new theory in `ThemeAccessibilityAuditTests` over every preset, and by the
   testimonial rules in `umbfy-site.css`.

   This moves one token, `color.text.muted`, and only away from the surfaces it sits on, so the schema-1 golden
   CSS hashes in `DesignTokenFoundationTests` were re-baselined with that reason recorded next to them. An
   existing site's muted text gets slightly darker on upgrade; nothing else in its CSS changes.

### Observations that are not gate failures

- **Static assets are served without `Cache-Control: max-age` on this host.** 65–93 asset responses per kit had
  no caching directive. That is the Development environment's static-file behaviour, not a package defect; a
  production site sets caching in its own host configuration, and `deploy/docker` already does.
- **Three images per kit have no intrinsic `width`/`height`.** Measured CLS was 0 on every page, so this is not
  currently costing layout stability, but adding dimensions would make it robust on a slow connection. Tracked
  for a follow-up, not a V1 blocker.
- **axe reported `color-contrast` as *incomplete* on some pages** (and `label-content-name-mismatch` on two).
  Incomplete means axe could not decide, usually text over an image; these were reviewed in the screenshots and
  none is a violation. They are listed per page in `report.json`.

### Not covered by this gate

Keyboard-only traversal, screen-reader announcement, and the backoffice editing surfaces are not measured here;
axe is a static check of the rendered front end. The component-level keyboard behaviour is covered by the
component tests and by #437/#438.
## 3. Installation, upgrade and artifact integrity

**Gate:** a validation run proves the artifact it actually installed, and an upgrade leaves a live website intact.

| Gate | Result, measured 2026-12-21 on `ff1c900a` | Evidence |
| --- | --- | --- |
| Clean-host install, Umbraco 17.9.0 and 18.4.0 | 4/4 scenarios; both `installed` scenarios report the same `sourceId` and `sha256` at install **and after restart** | `artifacts/starter-kit/runs/` |
| Artifact integrity | 13/13, source id `55b0edbc…:clean`, nupkg SHA-256 `8DF501F3…`; both refusal paths exercised (no provenance, tampered bytes) | `artifacts/starter-kit/integrity/<runId>.json` |
| Real-content upgrade, Umbraco 18 | 9/9; `0.100.0` (`site-builder-v55`) → `0.103.0` (`v59`); 143 document types and 1326 properties before and after, none removed; 17 documents, none lost; unpublished edit survived; front end served the published version; rollback restored the page | `artifacts/starter-kit/upgrade/<runId>/` |
| Real-content upgrade, Umbraco 17 | 9/9, same assertions | `artifacts/starter-kit/upgrade/<runId>/` |

Re-run later the same day against the current branch (`28cae3fb`, package source tree `b367deae…:clean`), as
#266 asks and the PR review required:

| Gate | Result, measured 2026-12-21 on `28cae3fb` | Evidence |
| --- | --- | --- |
| Artifact integrity | **16/16**, three checks added: the artifact ships no `content/` or `contentFiles/` entry, no build file with a `<Target>` that would run in a consumer's build, and no loose `.cshtml` — so nothing in the package can reach a file of the customer's own | `artifacts/starter-kit/integrity/20261221-122128.json` |
| Real-content upgrade, Umbraco 18 | **9/9**; `0.103.0` (`site-builder-v51`) → `0.104.0` (`v59`); 141 → 143 document types, 11 properties added and none removed; every document, the unpublished edit, the published page, the version history and rollback intact | `artifacts/starter-kit/upgrade/upgrade-20261221-121421/` |
| Real-content upgrade, Umbraco 17 | **9/9**, same assertions | `artifacts/starter-kit/upgrade/upgrade-20261221-121809/` |
| Multisite isolation (new) | Every website is snapshotted before the upgrade and compared after: one that does not hold the edited page keeps its documents and serves the same bytes from the same address. 2 websites on each channel | `.../content/content-verify.json` |

The stale artifact found in the tree before this run was built from source `637b6679…` on 20 December, which is
exactly the identity gap the PR review flagged; gate 9 now fails closed when an artifact cannot name its build.
See [ARTIFACT-INTEGRITY.md](ARTIFACT-INTEGRITY.md) and [UPGRADE-VALIDATION.md](UPGRADE-VALIDATION.md).

## 4. Dependency resolution on nuget.org — BLOCKED

**Gate:** a customer restoring the package from nuget.org can resolve its whole dependency graph.

```bash
pwsh -File scripts/Validate-ReleaseDependencies.ps1 \
  -NupkgPath artifacts/packages/StarterKit/UMBFY.Umbraco.StarterKit.0.104.0.nupkg
```

Result, 2026-12-21:

```
OUT OF RANGE on nuget.org: UMBFY.Umbraco.Shared published=1.0.0 but none satisfies [1.1.0,2.0.0)
FAIL: Required dependency 'UMBFY.Umbraco.Shared' is published, but no available version satisfies the declared range [1.1.0,2.0.0)
FAIL: Required dependency 'UMBFY.Umbraco.Hub' is not available on configured sources: https://api.nuget.org/v3/index.json
```

- `UMBFY.Umbraco.Hub`, required at `[1.0.0,2.0.0)`, is **not published on nuget.org at all**.
- `UMBFY.Umbraco.Shared` is published only at **1.0.0**, below the required floor of `1.1.0`.

Until both are on nuget.org the Starter Kit is not publishable. Publishing is the owner's action; nothing here
works around it, and the declared ranges are **not** to be lowered to make the gate pass — the package uses
contracts added in Shared 1.1.0.

Until this run the gate reported `FOUND on nuget.org: UMBFY.Umbraco.Shared versions=1.0.0` and passed: its
nuget.org branch only asserted that the package id existed, never that a usable version did. It now parses the
declared range (inclusive and exclusive bounds, bare floors, exact pins) and requires at least one published
stable version inside it; a prerelease never satisfies a stable range.

## 5. Browser QA suites

**Gate:** every registered layout and component has an explicit acceptance result.

```bash
pwsh -File scripts/ci/Invoke-StarterKitQa.ps1
```

Result, 2026-12-21 (Chromium, 1440 / 768 / 390): **160 passed, 0 failed**; acceptance 516 pass / 153 skipped /
0 fail / 0 blocked over 669 rows. Skipped rows name the variant and the reason — nothing is silently dropped.
Visual regression passes on Linux baselines; Windows baselines are still to be recorded on the self-hosted runner
and are reported as BLOCKED rows rather than skipped. See [QA-PIPELINE.md](QA-PIPELINE.md).

## 6. What a release still needs

1. Owner publishes `UMBFY.Umbraco.Shared 1.1.0` and `UMBFY.Umbraco.Hub 1.0.0` to nuget.org (gate 12).
2. Gates 1–14 re-run on the self-hosted Windows runner, so the results are GitHub CI results and not local ones (gate 15).
3. Windows visual-regression baselines recorded on that runner (gate 14).
4. `scripts/verify.sh` clean on the release commit (gate 5).

No gate may be weakened, skipped or re-baselined to turn a failure green, and no release is published without owner
approval.

## 7. What the self-hosted CI run found

The first run of the QA workflow carrying the artifact-integrity step failed on that step
([run 50716261731](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/actions/runs/50716261731)), which is the gate
doing its job rather than a flake:

```
Packing StarterKit: no packed artifact
'tsc' is not recognized as an internal or external command
npm error command failed … tsc && vite build
Command failed (1): npm run build --workspace @umbfy/umbraco-starter-kit
```

Three real defects, all fixed on this branch:

1. **The workflow never installed the workspace.** `npm ci` ran only inside `Invoke-StarterKitQa.ps1`, which comes
   *after* the integrity step; packing runs the client build, so `tsc` was not on PATH. An `Install workspace
   dependencies` step now runs before the integrity step.
2. **A failing pack left no evidence.** The pack threw outside the check harness, so no report was written and the
   evidence upload warned "No files were found". Packing and inspection are now wrapped: a failure is recorded as
   the `the-artifact-could-be-packed-and-inspected` check, the report is still written, and the step still fails.
3. **`artifact-names-the-commit` was a false positive.** It required the artifact's recorded commit to equal HEAD,
   so any later commit touching nothing in the package invalidated a perfectly good artifact. It is now
   `artifact-names-a-commit-in-this-history`: the recorded commit must be HEAD or an ancestor of it. The source id
   already pins the packaged tree, and an artifact from an unknown or divergent commit still fails.

Local re-run after the fixes: **13/13 PASS**.

The `runner.*`-in-job-level-`env:` parse error noted in `CLAUDE.md` is **no longer present**: all twelve
occurrences across the workflows sit on the `setup-dotnet` step, which is the correct form, and both `CI` and
`Starter Kit QA` create jobs for this branch.

## 8. The verify sweep, and what a container cannot prove

`scripts/verify.sh` on `17276b63` ran every area (a change under `scripts/` is treated as global) and reported
**FAILED**. What it actually found:

| Area | Result |
| --- | --- |
| Hygiene | no secrets, forbidden files or model ids in the change |
| Clients (8 packages: build, lint, check, test) | all passed |
| Starter Kit, Umbraco 18 and 17 | 2162 + 6 + 5 passed per channel, 0 failed |
| Architecture, Content Guard, Environment Manager, Hub, Media Order, Property Rules, Ecosystem Api/Domain/Portal, Web | all passed on both channels |
| Collaboration (`Tests`, `IntegrationTests`) | 14 failures per channel — **Redis was not running**. Started it (`redis-server --daemonize yes`) and re-ran: 132/132 and 18/18 on Umbraco 18 **and** 17 |
| `UMBFY.Ecosystem.Infrastructure.Tests` | 16 failures per channel, all `SqlServerPersistenceTests` — they need a SQL Server instance, which this container does not have. **Not verified here**; they must pass on the self-hosted runner |

Neither group is attributable to this branch: nothing under `src/Extensions/Collaboration` or
`src/Ecosystem` changed on it. To stop these reading as code defects, `verify.sh` now probes `127.0.0.1:6379`
and `127.0.0.1:1433` before running and warns when nothing answers. It warns only — no test is skipped and no
failure is suppressed.

So gate 5 is **PARTIAL**, not passed: the 16 SQL Server tests have to be run somewhere that has SQL Server
before the release PR leaves draft.

## 9. Fresh install: the first publish is no longer refused

The known V1 blocker — on fresh installs Content Guard's Publish Guard cancelled the starter Home publish with
`IndexUnhealthy` — had this cause: the dependency index store reports an index that has **never been built** as
unhealthy, and the bootstrap rebuild is scheduled in the background once Umbraco reaches `RuntimeLevel.Run`, so a
publish arriving first was refused with nothing an editor could do about it.

Fixed as an ordering change in Content Guard (see its CHANGELOG): Publish Guard initialises an index that has never
been built and waits up to `UMBFY:ContentGuard:PublishGuard:IndexInitializationWaitSeconds` (default 60, `0`
restores the immediate decision) before deciding, then judges on real dependency data. It is not a bypass, and six
tests pin that: an index with a recorded error is never rebuilt by the guard, a bootstrap that leaves the index
unhealthy or that throws still refuses the publish, and with the wait disabled the old immediate refusal stands.

| Check | Result, 2026-12-21 |
| --- | --- |
| Content Guard tests, Umbraco 18 | 517/517 (511 before, plus the 6 new) |
| Content Guard tests, Umbraco 17 | 517/517 |
| Architecture boundaries | 62/62 |
| Fresh unattended install of the validation host on a new SQLite database | starter content published — 67 "has been published" entries, **0** Publish Guard cancellations; the content tree shows the starter website and Global Configuration as `Published` |

One honest caveat: in this container the bootstrap won the race anyway (the index finished initialising at 06:25:27,
before the schema install completed at 06:25:54), so the fresh-install run demonstrates that publishing works, not
that the old code would have failed there. The race is timing-dependent — a slower host, or an existing site whose
first rebuild has thousands of nodes to scan, is where it bites. The decision logic itself is covered by the tests.

## 10. NU1903: measured, attributed and documented

The audit recorded "every clean-host restore reports `Microsoft.Bcl.Cryptography` 10.0.2 vulnerable
(GHSA-jhxf-6qff-p2jg), transitively through Umbraco. A consumer sees the warning on install." That is now measured
rather than argued, by `scripts/Validate-StarterKitAdvisories.ps1`, which restores a **vanilla** Umbraco consumer
project and one with the packed Starter Kit from the local feed, at each pinned host version, and compares their
`dotnet list package --vulnerable` output.

Result, 2026-12-21, package `0.103.0` from source `55b0edbc…:clean`:

| Check | Result |
| --- | --- |
| `umbraco-17-starter-kit-adds-no-advisory` | PASS — vanilla 17.9.0 has 1 advisory package (`Microsoft.Bcl.Cryptography`); installing the Starter Kit adds none |
| `umbraco-18-starter-kit-adds-no-advisory` | PASS — same for 18.4.0 |
| `umbraco-17-documented-pin-clears-the-cryptography-advisory` | PASS — with `Microsoft.Bcl.Cryptography` 10.0.16, **0** advisory packages remain |
| `umbraco-18-documented-pin-clears-the-cryptography-advisory` | PASS — same for 18.4.0 |

Evidence: `artifacts/starter-kit/advisories/<runId>.json`.

**10.0.16 is the first patched version**, found by bisecting against NuGet's audit database: 10.0.3, 10.0.9, 10.0.13
and 10.0.15 are all still reported; 10.0.16 is clean. 17.9.0 and 18.4.0 are the newest Umbraco releases on nuget.org
and both resolve 10.0.2, so there is no Umbraco version to move to — which is why the remedy is a consumer-side pin
and not a change to the supported range.

The pin is **not** shipped inside the package. That is a deliberate standing decision recorded in
`src/Platform/UMBFY.Umbraco.Web/UMBFY.Umbraco.Web.csproj` ("Host only; never in a packed extension"), and this work
keeps to it: a library that pins a floor for an advisory it does not cause imposes that floor on every consumer for
as long as the line survives. Instead the one-line pin is documented where a customer meets the warning
([QUICKSTART](QUICKSTART.md#the-nu1903-warning-you-will-see-and-the-one-line-that-clears-it)), and the gate above
keeps the claim honest: if the Starter Kit ever does add an advisory of its own, or the documented pin stops
clearing this one, the gate fails.

## 11. The listing and the README a customer reads first (#269)

Everything below is what someone sees *before* they install, where a mistake is public and cannot be corrected
without a new submission. None of it is checkable by reading the package's code, so it is pinned by
`ReleasePrepTests` (5/5) and re-measured from the packed artifact.

| Checked | Was | Now |
| --- | --- | --- |
| Relative links in the packed README | 9, of which 6 resolved to nothing even in the repository (wrong depth) | 0 — all absolute GitHub URLs, and every docs target they name exists |
| Marketplace author avatar | `avatars.githubusercontent.com/u/UMBFY` → **HTTP 400** | `avatars.githubusercontent.com/UMBFY` → HTTP 200 |
| Marketplace issue tracker | `UMBFY/UMBFY-Packages` — not the repository the V1 issues are in | `UMBFY/UMBFY.Umbraco.Ecosystem/issues` |
| Marketplace description | No channels named, no scope | Names Umbraco 17 and 18; counts pinned to source by test |
| `PackageReleaseNotes` | The literal string `See CHANGELOG.md` | The changelog's URL |
| `umbraco-marketplace.json` in the nupkg | Absent | Still absent, **by design** — the Marketplace reads it from `PackageProjectUrl`, which points at the folder holding it. Now recorded in the csproj so it is not "fixed" |

Counts in the listing are recalculated from source, not carried over: **36** components, **185** variants
(`ComponentRegistry` + `SupportedVariants`), **37** property editors (`PropertyEditorCatalog.All`).

Re-measured on `2f7327cb` after the fixes: pack `4e13f5cd…:clean`, `Validate-Package.ps1` **VALID**, artifact
integrity **13/13**, and the nuspec carries the MIT expression, the icon, the README and the release-notes URL.

Re-measured again after the `0.104.0` bump, on `c721dab9`: pack `UMBFY.Umbraco.StarterKit.0.104.0.nupkg` from
source `c721dab93209d28df5687999d99de12fc1c71218:clean`, `Validate-Package.ps1` **VALID**, artifact integrity
**13/13**, advisory attribution **4/4** (on both channels the vanilla consumer has one advisory package and the
Starter Kit adds none; the documented pin leaves zero), Starter Kit **2177/2177 on Umbraco 18 and 2177/2177 on
17**, architecture **62/62**. Gate 12 still
fails with the same two issues — `UMBFY.Umbraco.Hub` is not on nuget.org, and `UMBFY.Umbraco.Shared` is published
only at `1.0.0` against the declared `[1.1.0,2.0.0)`. That is the owner's publish step, in that order, and nothing
about the bump changes it.

### Still open on #269, for the owner

1. ~~**The package version.**~~ Resolved 2026-12-21 at the owner's direction: bumped to **`0.104.0`**, which the
   tree's own comments and docs already described. `<Version>`, `Client/package.json`,
   `Client/public/umbraco-package.json` and `package-lock.json` were bumped together and a test now pins all four
   to the project, because a stale backoffice manifest misreports the installed package to an administrator. The
   changelog's accumulated work was cut under a `0.104.0` heading, matching this repository's practice of cutting
   at the bump rather than at publication. Every measurement below was re-run against the new artifact; the
   historical records (the `0.100.0` → `0.103.0` upgrade run, the 2026-12-21 gate run) keep the version they were
   taken at and were deliberately not rewritten.

   The re-run the bump triggers was then proved on a host that already carried the `0.103.0` schema, because that
   is the upgrade every existing site takes. Stored stamp
   `…|site-builder-v59|0.103.0|layouts-7b74c10f` → `…|site-builder-v59|0.104.0|layouts-7b74c10f`:
   **success=True, created=23, skipped=412**, no notes, no errors, 148 document types and 999 properties after —
   additive, nothing removed. The provisioning gate closed before it and reopened after ("requests get 503
   (Retry-After) until it is done"), so no request raced it.

   One thing that run exposed, worth knowing before the next host check: the validation host ships
   `"AutoInstallComponentSchema": false` in `src/Platform/UMBFY.Umbraco.Web/appsettings.json`, so a plain start on
   the bumped version does **nothing** and looks like a defect. The package's own default is `true`; the first
   attempt here sat for twelve minutes with an unchanged stamp until the setting was overridden.
2. **`LicenseType: Free` against licence-gated features.** Analysed in
   [docs/publishing/LICENCE-DECISION.md](../../publishing/LICENCE-DECISION.md), with the options costed and a
   recommendation. The short version: three packages — StarterKit (36 feature keys), ContentGuard and
   EnvironmentManager — carry their gating code inside an MIT-licensed assembly, so MIT grants every recipient the
   right to delete the check and redistribute. Nothing is on nuget.org yet, so this costs a day now and cannot be
   undone for any version once published. **Owner's decision; nothing has been applied to the code.**
3. **Release notes for the published version.** The changelog's `0.104.0` section holds everything since
   `0.104.0`; cutting it under a version heading again at publication is the owner's release step.

## 12. The HTTP surface, measured (#268)

**Gate:** nothing this package adds is reachable by somebody who should not reach it.

Two halves, because neither alone is enough. `Sk268ApiSurfaceTests` holds the inventory — it reflects over the
package assembly, so the list cannot drift from the code — and `tests/qa/suites/19-endpoint-security.spec.mjs`
makes the requests an anonymous caller can make against a running host.

| Check | Result |
| --- | --- |
| Every management API controller states its own authorization policy | 12/12 — `SectionAccessContent` or `RequireAdminAccess` |
| Nothing in the package carries `[AllowAnonymous]` | none |
| State-changing starter-site endpoints require an administrator | 7/7, including the submissions export and delete |
| The public endpoints are only the five that were agreed, each with the guard written next to it | pass |
| No management route answers an unauthenticated caller | 12/12 answered 401 |
| The theme asset store serves nothing outside itself | 5 traversal attempts, all 404 |
| The theme stylesheet is immutable and `nosniff` | pass |
| A form post without an anti-forgery token is refused | pass (400) |
| The Instagram OAuth callback refuses a state it did not issue | pass, no server error |

Both channels: **15/15 across 1440 / 768 / 390 on Umbraco 18** and **15/15 on Umbraco 17** (2026-12-21).

### Two findings, both fixed

1. **The form-submission export and delete were open to any Content-section user.** Listing enquiries is an
   editor's job; taking a CSV copy of every enquiry ever sent, or deleting one for good, is personal data and
   an irreversible act. Both now require an administrator, like the rest of that controller's writes.
2. **Two controllers leaned on the base class's "any authenticated backoffice user".** `StarterKitThemes` and
   `StarterKitPropertyEditors` now state `SectionAccessContent` themselves, so the whole surface reads the same
   way and the inventory test can insist on it.

## 13. Keyboard and ARIA on the interactive components (#268)

**Gate:** the components a visitor operates can be operated from the keyboard, and say what they are doing.

axe is a static check: it cannot press a key. `tests/qa/suites/20-interactive-a11y.spec.mjs` finds the
Component Showcase pages that demonstrate each pattern — by the markup hook, from the site itself, so a pattern
no page demonstrates fails the run rather than disappearing — and then operates it.

| Pattern | What is proven |
| --- | --- |
| Tabs | one tab stop for the set (roving `tabindex`), arrow keys and Home/End move the selection, `aria-selected` follows, and only the chosen panel is visible |
| Accordion | Enter on the summary opens and closes the panel, and `details.open` reports the state |
| Carousel | the controls are real buttons with accessible names, reachable by Tab, and Enter moves the track (at the width where the track overflows) |
| Lightbox | Enter opens the viewer, focus lands on a named control inside it, arrow keys move within it, Escape closes it and focus returns to the image that opened it |

Result, 2026-12-21: **12/12 across 1440 / 768 / 390 on Umbraco 18** and **12/12 on Umbraco 17**.

### What it found

**The Image Gallery was demonstrated by an empty page.** Its fixture, harvested from the Blank kit, had three
items with captions and no pictures; the renderer hides a gallery with no items, so the page carried the
labels and nothing else — while the component acceptance report still read "Accepted" for all five variants,
because the plan contained the block. The showcase now ships its own gallery fixture (five packaged pictures,
lightbox on), all five variants render, and two checks make the class of defect visible rather than silent:

- `04-component-render` now **fails** a component whose page carries no block of it at all, where it used to
  record five SKIPPED rows and pass;
- the lightbox test above needs a real gallery to operate.

Acceptance after the fix, desktop: 177 PASS, 48 SKIPPED (31 of them site chrome that has no page of its own),
0 FAIL.

## 14. A defect this run found outside the Starter Kit (Content Guard)

Not a Starter Kit gate, recorded here because it was found by one and it blocks a Starter Kit lifecycle step
on a host that has both packages.

**Deleting content in the first minutes after a host starts is blocked for five minutes and then refused.**
The QA pipeline's setup step removes and reinstalls the Component Showcase. Run against a host that had just
started, the `DELETE …/starter-sites/{id}/showcase` call took the full 600 s client timeout and the showcase
was not removed. The host log says why:

```
Content Guard Safe Delete impact lookup failed for target 47f5a07b-… (the showcase root)
Umbraco.Cms.Core.DistributedLocking.Exceptions.DistributedWriteLockTimeoutException:
  Failed to acquire write lock for id: -333
   at …SqliteDistributedLockingMechanism.SqliteDistributedLock.ObtainWriteLock()
   at …Scope.get_Database()
   at …NPocoDependencyIndexStore.GetDiagnosticsAsync(…)
   at …SafeDeleteImpactQuery.GetImpactAsync(…)
Safe Delete blocked destruction of 47f5a07b-… (Content). Reason=IndexLookupFailed.
```

Then the same again for the media tree (`-334`), which is where the second five minutes went. Safe Delete asks
the dependency index for its diagnostics before every destructive operation; while the index is being built
after a start, that read waits on a write lock it cannot get, times out, and Safe Delete — correctly, given
what it was told — refuses the delete.

The same run on the same host, once warm, removes and reinstalls the showcase in **17 s** (and again in 21 s
after a rebuild), so this is startup-only and reproducible by restarting the host and deleting immediately.

It is the same shape as the Publish Guard defect fixed on 2026-12-21, where a fresh install's first publish was
cancelled because the index had never been built; that fix waits for initialisation
(`PublishGuard:IndexInitializationWaitSeconds`). Safe Delete has no equivalent. Owner's call whether that fix
is extended to Safe Delete now or tracked as Content Guard work; it is not a change to this package.


## 15. A third finding: a showcase can be published and unreachable, and the install says it is fine

Found while bringing the two suites above onto the Umbraco 17 host, and fixed in this branch.

An install that is cut short part-way leaves the pages **published in the database** while the published
content cache never hears of them. The symptom on the 17 host: `document/urls` answered `urlInfos: []` for
every showcase page, the front end answered 404, and the status endpoint reported
`installed: true, pages: 44, missingPages: 0` — because `Status` asks whether each page exists and is
published, which it is. Pressing **Install** again then took the quick path ("nothing missing, nothing to
write") and answered `success: true` with no warning, so nothing the operator could do from the backoffice
repaired it; only a restart did.

How it was reached: the remove-then-install cycle on this host hit a locked SQLite database at scope exit.
The pages had already been created and published (44 `has been published` lines in the host log), and the
install then failed closed with `SQLite Error 5: 'database is locked'` and HTTP 400 — correct behaviour for
the install itself, but it leaves exactly the half-state above.

**Fix:** the quick path now re-registers the URL segments before answering, reading the recorded pages **by
key from the database** rather than walking the branch — a branch walk reads the same published cache that is
the problem, so it finds nothing to register. If that write fails the call still succeeds but says "The pages
are installed, but their addresses will only work after the next restart", so the dashboard stops claiming a
working showcase it cannot serve.

Status: the defective state was **observed** (published pages, empty `urlInfos`, install reporting success),
the fix is in place and the full suite passes on both channels, and a restart is still the recovery for a
cache that is already stale. The repair path itself has **not** been reproduced end to end on a host: the
state only arises from an install that crashes mid-flight, and restarting the host to pick up the fix also
clears the condition. PENDING a run on a host where the crash is forced.

The lock contention behind it is the Content Guard startup defect in section 14, seen again: on this host the
publish loop stopped for 9 min 40 s waiting for a write lock before failing.


## 16. Re-verification of the gates this branch's last five commits touch (2026-12-22, `8e0535ce`)

Five commits since the register was last measured changed the page template (`showPageBanner`,
`showPageBreadcrumbs` and the visually hidden `h1`), the header CSS, the block settings tabs, the Component
Showcase generator (`showcase-v2`) and the Site Map's Start Page. Two schema stamps moved
(`starter-kit-site-builder-v60`, `starter-kit-component-schema-v22`). These are the gates that cover them.

| Gate | Command | Result |
| --- | --- | --- |
| 1, 2 | package tests, both channels | 2200/2200 on Umbraco 18 and on 17 |
| 3 | architecture | 82/82 |
| 4 | client bundle | built |
| 7 | suites `02-schema`, `03-showcase-lifecycle`, `11-seo`, `12-accessibility` | **49/49**, three viewports, Umbraco 18 |
| — | suite `09-navigation` | 9/9, three viewports |
| 14 | suite `15-visual-regression` | **no valid measurement** — see below |

The showcase was removed and generated afresh by the pipeline's setup step before that run, so the 49 cover
the new generator, not a showcase left over from an earlier version.

### Gate 14 was not measured, and its baselines were not touched

25 of 33 screenshots matched; the 8 that did not are the home page at two viewports and the six design-system
pages at 390px. Every difference is the **website's name**: the committed baselines were taken against the
website the pipeline generates ("QA Blank"), and this run used a pre-existing QA website ("My Website"), whose
name in the logo, breadcrumb and footer shifts the page by a pixel and cascades. Typography, spacing, colour
and the header are identical. That is neither a pass nor a regression, so nothing was approved: the run set
`CI=1`, under which Playwright writes no baseline, changed or missing. The gate has to run against the website
the baselines belong to.

### Three things this run established about the pipeline itself

- **The website's host name must resolve on the machine.** `page.request` — the API context the SEO suite uses
  for `/robots.txt` and `/sitemap.xml` — does **not** honour Chromium's `--host-resolver-rules`, which the
  config sets for page navigations, so it resolves through the operating system and fails with `ENOTFOUND`
  where `qa-blank.test` is not in the hosts file. The hosts entry in QA-PIPELINE.md is not optional; without
  it two SEO cases fail for a reason that has nothing to do with the product.
- **Pointing the suite at a loopback address fails the SEO gate by design.** `127.0.0.1` and `localhost` are
  default non-production hosts, so `/robots.txt` correctly answers `Disallow: /` with no `Sitemap:` line. Run
  the suite against the site's host name, as the config's default does.
- **Removing the showcase can outlast the client's 600 s timeout on SQLite.** The same `DELETE` that finished
  in an earlier run the same day exceeded ten minutes on the second, on a database that had been through
  several remove-and-install cycles; the host stayed healthy and the showcase stayed installed. The Remove
  action on a SQLite site needs either a longer client timeout or a background job before V1 is called done;
  it is recorded here as a risk, not as a failure of the gate.

### What the re-run confirmed about the card images

A showcase generated from scratch by the pipeline (not by repairing one page) renders card media on
`/component-showcase/cards-and-listings/card-grid/`, which is the fix in `11f00d20` arriving through the
normal install path.


## 17. Gate 14 re-measured on Linux (2026-12-22, `f0817bc6`)

The run in section 16 was not a measurement: the website it ran against was named differently from the one
the baselines were captured on, so every screenshot differed by a few pixels of chrome. The host was rebuilt
from this branch, its theme put back to the design the baselines were taken on, and the suite run again at
the three widths with `CI=1`, under which Playwright writes no baseline.

| Result | Count |
| --- | --- |
| Matched the committed baseline | 22 |
| Differed | 2 — the home page at 1440 and 390 |

Both differences were looked at rather than assumed. The home page carries the website's name in its own
copy and in the header: the baselines read "QA Blank", this host reads "My Website", which also wraps the
hero heading onto a second line and makes the page 58px taller. Everything else on the page is identical,
and the same page matches at 768, where the heading wraps the same way either way. Setting the site's
`siteName` to the baselines' value did not change it, because the heading is page content written when the
website was created, not a setting.

So this is a fixture difference, not a visual regression, and the design is unchanged on the 22 pages that
could be compared. **No baseline was approved, written or replaced.** A clean 24 of 24 needs a website
seeded with the baselines' name; the pipeline's own `setup` project creates one, which is how CI will run it.


## 18. The showcase install and removal on SQLite (2026-12-22, `db342e22` + this commit)

Section 16 recorded a removal that outran the pipeline's 600-second client timeout and put it down as a risk
against the Remove action. Measured properly, that is not what it is.

| Measurement | Result |
| --- | --- |
| Remove a 44-page showcase, host warm | **4.3 s**, `pagesRemoved: 44`, no warnings |
| Install 44 pages, backoffice open in another tab | **failed after 584 s**: `SQLite Error 5: 'database is locked'` |
| Install the same pages, nothing else touching the database | **succeeded** |

The host log puts the failure at scope exit, in Umbraco's own relation-tracking handler
(`ContentRelationsUpdate.PersistRelations`), waiting out SQLite's busy timeout. SQLite allows one writer, so
a long write — forty-odd pages created and published in one scope — fails at the end if another connection
is busy with the database; the backoffice polling in a second tab is enough. SQL Server, which production
uses, is not affected, and the Remove action itself is not slow.

What the failure left behind matters more than the failure. Pages are published through the content service,
which commits as it goes, so the run that reported "could not be installed" had in fact written and published
all 44 pages: the next install found them all and returned in 0.5 s with nothing to do. A person reading the
failure would have gone looking for a clean website. The failure now reports how many demonstration pages are
standing and what to do with them, and a locked database is reported in words rather than as a raw SQLite
error.

## 18. Real-content upgrade, re-measured on `b66ec8a5` (2026-12-22)

Run because the commits since the last measurement change what an upgrade does to an existing site: the
installer now brings the package's current help text to properties that already exist, and the schema stamp
moved to `starter-kit-component-schema-v23`. The baseline is `0.103.0`, so the run crosses exactly those
changes.

```bash
pwsh -File scripts/Validate-StarterKitContentUpgrade.ps1 -Channel 18 \
  -FromNupkg UMBFY.Umbraco.StarterKit.0.103.0.nupkg
pwsh -File scripts/Validate-StarterKitContentUpgrade.ps1 -Channel 17 -FromNupkg …
```

| Channel | Result | Evidence |
| --- | --- | --- |
| Umbraco 18 | 11/11; 14 properties added, none removed; no document lost; rollback restored the page | `artifacts/starter-kit/upgrade/upgrade-20261222-103051/` |
| Umbraco 17 | 11/11; 14 properties added, none removed | `artifacts/starter-kit/upgrade/upgrade-20261222-103302/` |

The 14 added properties are this release's new fields, Page Title Banner Look among them. Nothing was removed
and no content was lost, which is what ADR-0011 requires of an upgrade.

## 19. Browser QA, re-measured on `b66ec8a5` (2026-12-22)

227 of 232 checks passed on Umbraco 18, Chromium, at 1440 / 768 / 390. The run was on a development host with
SQLite, so Firefox and WebKit were left out (`UMBFY_QA_BROWSERS=chromium`); the cross-browser figure in the
gate register is still the 2026-12-21 CI run.

Five checks failed. Neither cause was a product defect, and both are closed:

- **`robots.txt` (3 failures, one per viewport).** The test asserted that `robots.txt` names a sitemap, full
  stop. On a loopback host the package correctly answers `Disallow: /` and advertises no sitemap, because a
  staging host must not be indexed — so a correct answer failed the check. The test now states the whole
  contract and asserts the half that applies: a host that refuses crawlers must advertise no sitemap, and a
  production host must point at `/sitemap.xml` and keep `/umbraco/` out. Both halves were then executed: 3/3
  against the loopback host, and 3/3 against a host name that is not in the non-production list, where the
  package served the production answer. The test is stricter than it was, not looser.
- **Visual regression, home page at desktop and phone (2 failures).** The website on this host is named
  "My Website"; the baseline host's was named "QA Blank". The longer name wraps the hero heading onto a second
  line, which makes the page 58px taller and shifts every pixel below it — 16% of the image. The expected and
  actual captures were compared directly to confirm that nothing else differs. **The baselines were not
  re-approved**: a baseline is only re-taken for a design change, and this is not one. It does say the home
  baseline is tied to a website name, which is worth removing when the suite next changes.

Two things the run exposed about the harness, both fixed in this commit:

- The QA scripts launched Chromium through `PLAYWRIGHT_CHROMIUM_PATH || undefined`, so gate 10 failed outright
  on a container whose browser is not where Playwright looks for it. A gate that only passes when whoever runs
  it remembers to export a variable is not a gate. `scripts/lib/chromium-path.mjs` now falls back to the
  container's browser when it is on disk, and the seven scripts share it.
- The destructive setup step refused to run against a website it did not create until `UMBFY_QA_ALLOW_SITE`
  named that exact website. That is the guard working: it is recorded here because a reader of a failed run
  should know it is a refusal, not a fault.

On this SQLite host the showcase re-install hit the documented single-writer lock on two of four attempts,
each time leaving the 44 pages it had written and saying so. That is the limit recorded in
[COMPONENT-SHOWCASE.md](COMPONENT-SHOWCASE.md), not a new defect, and it is one more reason the released
gate run belongs on SQL Server.

## 20. Release-candidate re-run on `develop` (2026-12-23, `ea205744` + this commit)

`develop` after the content groups, font sets and article widths (component schema `v39`, package `0.104.0`,
`Unreleased` in the changelog). Every result is a **local run** in the development container; nothing here is a
GitHub CI result. The package was packed from the commit (`sourceId …:clean`), not taken from an earlier nupkg:
`Validate-Package.ps1` validates whatever nupkg is in `artifacts/packages`, and the first attempt of this run
validated one built on 2026-12-22 until `Pack-Extension.ps1` was run first.

| # | Gate | Result |
| --- | --- | --- |
| 1, 2 | package tests | 2359/2359 on Umbraco 18 and on 17 (after the fixes below) |
| 3 | architecture | 82/82 |
| 4 | client bundle | built |
| 6a | advisory attribution | 4/4; the Starter Kit adds no advisory |
| 8 | clean-host install | 4/4 scenarios (17 and 18, baseline and installed) |
| 9 | artifact integrity | 16/16 |
| 10 | real-content upgrade 0.103.0 → current, 18 and 17 | **18 of 19 on each channel** — see below |
| 11 | package shape | VALID |
| 12 | dependencies on nuget.org | **BLOCKED — owner action**, unchanged: Hub not published, Shared only 1.0.0 against `[1.1.0,2.0.0)` |
| 13 | browser QA, 231 checks, Chromium, 1440/768/390 | **207 passed**; the 24 that did not are gate 14 |
| 14 | visual regression | **no valid measurement**: the host's website is "My Website" on a green theme, the baselines are "QA Blank" on the default theme (as in section 16). Nothing was re-approved |

### What the first browser run found, and what was fixed

The first run of gate 13 on `ea205744` passed 195 of 231. Apart from gate 14, four checks failed at all three
viewports:

- **Page Listing had no demonstration (product gap, fixed).** The stricter variant check from `966003f4` (a variant
  passes only with this component's own kind class) exposed that the showcase's Page Listing blocks listed
  nothing and were hidden as empty. The fixture came from the blank starter kit, whose listing had no source, and
  the showcase only re-pointed harvested `"page"` links, never a `$page:` reference in another field. Now the
  blank kit's listing lists Home's pages (`"content": "$page:home"`), and the showcase points any page reference it
  does not create at its own index. `ShowcaseBlueprintTests` asserts that no block names a page the plan does not
  create. This was SK-08.14's "Related Content kit sample".
- **Performance budget, 12 scripts against 10 (fixed at the cause).** 0.105 added Back to top and block video
  backgrounds as two more scripts on every page. The budget was not raised: a page now writes three scripts
  (header menu, Back to top, `umbfy-enhance.js`), and the loader imports each of the other ten only when the page
  has its markup. A site's own `<script>` tag for one of them still works. `EnhancementLoaderTests` pins the three
  and checks that every loader selector names a hook its script reads.
- **Visual pickers "not installed" (measurement fault, fixed).** The suite searched for `UMBFY -` with `take=200`;
  the package now ships 245 such data types, so Spacer Size fell past the first page. Each name is now searched
  on its own.
- **Getting Started ticks 54 against 6 (measurement fault, fixed).** The dashboard shows a checklist for every
  website; the test compared the whole page with the first website's steps, which only held on a host with one
  website. It now compares every website and requires the step count to match exactly.

After the fixes all four pass at all three viewports, and the full run passes 207 of 231 (the 24 are gate 14).

### Gate 10: an untouched website's page changed — owner decision

Everything an upgrade must keep was kept on both channels: 61 documents, the unpublished edit, the published page,
the version history and the rollback; 23 properties added and none removed. One check failed: "every other website
came through untouched" compares the home page of a website nobody edited, byte for byte, before and after the
upgrade. It differed by exactly the script tags 0.105 writes on every page (Back to top, and now the loader). No
content changed. The check is doing what it says, so it was left as it is. Whether a release may change the
markup every page carries (and so whether this check should compare content rather than bytes) is the owner's
decision, not something to settle by editing the gate.

**Decided 2026-12-23:** the owner chose to compare content, not bytes. See
[UPGRADE-VALIDATION](UPGRADE-VALIDATION.md#the-rule-for-a-website-nobody-edited-owner-decision-23-december-2026).

Re-measured on this commit (packed from it, `sourceId c0081b44…:clean`): clean-host install 4/4, integrity
16/16, upgrade 18 of 19 on each channel. The untouched home page is now 586 bytes *smaller* than before the upgrade
(57 547 → 56 961 on 18): the same script tags, fewer of them. Same decision as above.

### Showcase install on SQLite

The setup step hit `SQLite Error 5: database is locked` on its first two attempts this session, then installed in
20 seconds on a restarted host. This is the documented single-writer limit (section 18), not a new defect; the
release run belongs on SQL Server.

## 21. Browser QA on Umbraco 17 (2026-12-23, `develop` `eba58d2e`)

The first full browser run on Umbraco **17.9.0**: until now every browser measurement was on 18 and 17 was
covered only by package tests and the clean-host install (gate 8). A local Umbraco 17 host
(`-p:UmbracoChannel=17`; the running binary's deps file names `Umbraco.Cms.Core 17.9.0`), a new SQLite database,
the blank kit installed by first boot, then the whole suite with its setup (the Component Showcase generated on
that website). Chromium at 1440, 768 and 390. Local run; not a GitHub CI result.

| Suite | Umbraco 17.9.0 | Umbraco 18.4.0 (section 20, same suites) |
| --- | --- | --- |
| 00 setup (showcase generated) | 1/1 | 1/1 |
| 01 smoke, 02 schema, 03 showcase lifecycle | 18/18 | 18/18 |
| 04 component render, 05 design system | 33/33 | 33/33 |
| 06 backoffice editors, 07 Block Grid, 08 editing round trip | 12/12 | 12/12 |
| 09 navigation, 10 forms, 11 SEO | 27/27 | 27/27 |
| 12 accessibility, 20 interactive accessibility | 39/39 | 39/39 |
| 13 responsive, 14 performance | 18/18 | 18/18 |
| 16 first run | 15/15 | 15/15 |
| 17 maps and embeds | 15/15 | 15/15 |
| 18 phone menu | 15/15 | 15/15 |
| 19 endpoint security | 15/15 | 15/15 |
| 15 visual regression | 0/24 | 0/24 |
| **Total** | **208/232** | **208/232** |

Visual regression fails the same 24 on both channels for the reason in section 20: the baselines were taken on
another website and theme. It is not a measurement of either channel, and nothing was re-approved.

**What this settles for the V1 issues.** #270 (phone menu, suite 18), #271 (maps, suite 17) and #272 (safe and
HTML embeds, suites 17 and 19) now have the same browser evidence on both supported channels. Their checklists also
ask for a reviewed PR and documentation; those are the owner's to tick.

**SQLite, again.** The first attempt timed out in setup on `database is locked`: the host's first-boot import of the
blank kit and the run's own website creation wrote at the same time. A clean database, waiting for first boot to
finish, then running passed. The first attempt left a 51-node "QA Pipeline" website behind, the same partial write
section 20 describes. SQLite is a development database; the release run belongs on SQL Server.

## 22. Shared 1.1.0 and Hub 1.0.0 on nuget.org (24 December 2026)

Both were published by `release-package.yml` with nuget.org Trusted Publishing (no API key), from `main`.

| Package | Tag → commit | Release run | On nuget.org |
| --- | --- | --- | --- |
| UMBFY.Umbraco.Shared 1.1.0 | `Shared/v1.1.0` → `beab404d` | run 51361467803, attempt 2. Attempt 1 was refused on billing; making the repository public lifted that | pushed 05:58 UTC, listed by about 06:05 |
| UMBFY.Umbraco.Hub 1.0.0 | `Hub/v1.0.0` → `104d1b7e` | run 51523923123 | listed by about 06:17 |

Checks run locally, not in CI:

- **Clean install from nuget.org only.** I made two plain Umbraco sites, 18.4.0 and 17.9.0, each with a fresh package cache and `nuget.config` limited to nuget.org, and only `UMBFY.Umbraco.Hub 1.0.0` referenced. Both restored Hub 1.0.0 and Shared 1.1.0, installed unattended on SQLite and started. In each, the UMBFY section shows in the header, the Dashboard, Packages, Settings and Support views render, and no `/umbfy` request fails.
  - The only console error is `[UmbAuthClient] Token request failed: 400`. Umbraco shows it on its own Content section over plain HTTP too, and the pre-flight saw it as well.
- **Gate 12:** `Validate-ReleaseDependencies.ps1` on the Starter Kit 0.105.0 nupkg: `RELEASE-DEPS OK`. Shared `[1.1.0,2.0.0)` resolves to 1.1.0 and Hub `[1.0.0,2.0.0)` to 1.0.0.
- **Restore warning, not ours.** A plain Umbraco 18.4 site restores `Microsoft.Bcl.Cryptography 10.0.2` (NU1903, GHSA-jhxf-6qff-p2jg) through Umbraco's own `Microsoft.IdentityModel.Tokens 8.19.2`, which arrives via `Microsoft.Data.SqlClient` and OpenIddict. Neither Shared nor Hub references it. This repository pins 10.0.16 centrally for its own builds. A site can do the same by referencing `Microsoft.Bcl.Cryptography` 10.0.16 directly.

## 23. Fresh install from nuget.org dependencies, both channels (24 December 2026)

This is the install a customer gets now that Shared and Hub are public. The Starter Kit came from a local feed and everything else from nuget.org. These runs were local, not in CI.

**Artifact.** `UMBFY.Umbraco.StarterKit.0.105.0.nupkg`, packed by `Pack-Extension.ps1` in a clean worktree of `main` at `104d1b7e`. It is what a `StarterKit/v0.105.0` tag on that commit builds. The pack ran the package's tests: 2373/2373 passed.
- sha256: `049D500B14676087DBDD8D7D86D3B3DA675AA3DA0472DA4B079C56474E32F092`
- source tree: `5c776498…:clean`

| Step | Umbraco 18.4.0 | Umbraco 17.9.0 |
| --- | --- | --- |
| Clean host ready over HTTPS (unattended install, own SQLite database) | PASS, 40 s | PASS, 40 s |
| Artifact identity (sha256 and source tree) | PASS | PASS |
| Restored from nuget.org, as NuGet recorded it: Shared 1.1.0 and Hub 1.0.0 | PASS | PASS |
| First website (Agency & Studio, Studio), second website (Local Business, Harbor), edit, publish, front end, every shown image | PASS, 11/11 | PASS, 11/11 |
| Restart on the same database, same artifact | PASS, 5 s | PASS, 10 s |
| Both websites, the published edit and the front end after the restart | PASS, 6/6 | PASS, 6/6 |

Evidence: `artifacts/starter-kit/fresh-install/fresh-20261224-065455-u18` and `…-065139-u17`.

Two defects in the checks themselves were found and fixed on the way. Neither is in the package.

- **`sk-first-website.mjs` reused the token of the page's last request.** The dashboard sends nothing while an import runs, so a slow import outlived the token, and the check reported 401 and no websites. On a 401 it now gets a fresh token in a second tab and retries once.
- **A restart could leave a host running.** The new provenance block in `Run-StarterKitCleanHost.ps1` first landed between an `if` and its `else`, so a restart failed after it had launched its host. The orphan then slowed the next run. The block now runs before the host is launched.

Finding for the owner, not changed here: the Agency & Studio home page shows "Have a project in mind?" twice in a row, as the orange call-to-action band and then the dark footer band. This is kit content, visible on every new Agency & Studio site. **Fixed in 0.106.0:** the band now reads "Let's make your next launch count" with "Book an intro call". `NoKitPage_RepeatsTheFootersCallToAction` guards every kit. A new Agency website on Umbraco 18.4 shows the footer's question once.

## 24. #268: anti-spam, caching and the first paint, measured (24 December 2026)

This covers the #268 areas no gate measured yet. Host: validation host on Umbraco 18.4.0, SQLite, the QA Blank website with the Component Showcase. All runs were local.

| Check | Where | Result |
| --- | --- | --- |
| A filled honeypot is answered as a success and stores nothing | `10-forms` | PASS, 3 viewports |
| One visitor posting the contact form repeatedly is refused | `10-forms` | PASS: `200 200 200 200 200 429`, the default 5 per 10 minutes. The check deletes the enquiries it made: 0 rows left |
| Every package file a page loads carries the package version, and none loads twice | `14-performance`, 12 pages | PASS after the fix below, 3 viewports. It fails on the old loader: `umbfy-hero-video.js` was loaded with no version |
| No tag in the package's source names a front-end file by an unversioned path | `EnhancementLoaderTests` | PASS. It finds all five old files when run against `develop` |
| The colour scheme is decided before the first paint, light and dark emulation | `14-performance` | PASS: every stylesheet is a blocking `<link>` in the head, none is in the body, and the body's colours at first paint equal the final ones |
| Regression: smoke, navigation, forms, performance, phone menu, endpoint security, interactive a11y | 7 suites | 83/85 on the first run. The 2 failures are the race described below; after the fix, 12/12 three times in a row on a freshly restarted host |
| Package tests, both channels | `scripts/verify.sh` | PASSED: 2375/2375 on Umbraco 18 and on 17, architecture 82/82, client build, lint and tests |

### Defect fixed: an upgrade could leave visitors on the old CSS and JavaScript

The theme stylesheet is fingerprinted and `immutable`. The kit's own files are not:
- the paths are fixed (`/App_Plugins/UMBFY.StarterKit/umbfy-site.css`);
- they are served with no `Cache-Control`, only `ETag` and `Last-Modified`.

A browser may therefore reuse its copy heuristically. After an upgrade, a returning visitor could get 0.105's markup with 0.104's stylesheet, or the reverse.

`StarterKitAssets.Url` now writes `?v=<package version>` on every stylesheet and script tag the package emits:
- the site layout;
- the consent banner;
- motion;
- the component renderers;
- the backoffice component library.

`umbfy-enhance.js` passes its own query on to the scripts it imports. That matters because a module is evaluated once per URL: one script reached by two URLs would start the menu or a carousel twice. The browser check above asserts that it does not happen.

**Not changed:** the files still carry no `Cache-Control`. The host's static file middleware or a CDN decides that. With versioned URLs, a long `max-age` on `/App_Plugins/UMBFY.StarterKit/` is now safe to set there.

### Defect in a check, fixed: the carousel and lightbox tests raced the loader

`20-interactive-a11y` operated the carousel and the lightbox as soon as the document was parsed. Since 0.105, `umbfy-enhance.js` imports those scripts after that point. On a cold host, the test found the carousel controls still hidden, and Enter followed the gallery link to the image itself, which is the right behaviour without JavaScript. Both tests now wait for the page's scripts. The carousel test also asserts that its controls are visible before focusing them.

### Not measured here

- **The dark scheme itself.** The QA Blank design's dark block repeats its light colours, so the dark run proves the absence of a flash but not that a dark palette shows. A site with a distinct dark palette still needs one run.
- **Responsive images.** The QA Blank pages carry only the two logos. The kit-wide image audit in section 2 still stands; images on the other kits were not re-measured in this pass.
- **`hreflang` and multilingual SEO.** The QA website has one language. This is covered by the package tests only.
- **Umbraco 17 in the browser.** The change does not depend on the channel, and the package tests ran on both.

## 25. #265: the 0.106.0 release candidate, every component design in the browser (24 December 2026)

Branch `test/sk-265-rc-acceptance`, from `develop` `a62dfdde` (0.106.0). Release build, SQLite, QA Blank website
with the Component Showcase. Local runs, not GitHub CI.

| Check | Umbraco 18.4 | Umbraco 17.9 |
| --- | --- | --- |
| Schema upgrade 0.105.0 → 0.106.0 on an existing database | `success=True created=52 skipped=388` | `success=True created=253 skipped=371` |
| `04-component-render`: registered designs found on a page, in the browser | 159 PASS, 29 SKIPPED | 159 PASS, 29 SKIPPED |
| `21-variant-gallery`: one picture per design on the showcase | 161 pictures, 0 failures, 0 console errors | 161 pictures, 0 failures, 0 console errors |

The 159 are exactly the variants [COMPONENT-ACCEPTANCE.md](./COMPONENT-ACCEPTANCE.md) lists as Accepted. The 29
skipped are the 25 site chrome designs, the 2 Button Group designs and the 2 sample designs the QA host
registers for itself (`sample.split-hero`, `sample.wide-cards`). The gallery's 161 are the 159 plus those two.

### Defect fixed: Columns blocks did not say which design they showed

The Two Columns and Three Columns blocks wrote no `data-umbfy-variant` and always carried
`umbfy-component--variant-default`. The other 34 components name their design, so the browser pass could not
tell `two-equal` from `thirty-seventy`, and a page-level style or analytics hook could not either.
The blocks now write the registry variant (`two-equal`, `thirty-seventy`, `seventy-thirty`,
`twenty-five-seventy-five`, `seventy-five-twenty-five`, `three-equal`), and the Section Container writes `default`.
There is one table from the stored Column Widths value to the variant (`LayoutBlockMapper.RatioVariants`), and the
showcase builds its demo from it. No CSS targeted the old class.

The registry labels said 30/70 and 70/30, while the block stores and renders 33/67 and 67/33. The labels now say
33/67 and 67/33. The ids are unchanged, so nothing stored moves.

### Defect in a check, fixed: three components were matched on the wrong kind class

The acceptance helper took the kind from the component preview (`faq-accordion`, `pricing-table`, `columns`,
`section-container`). On a page, those blocks carry `faq`, `pricing`, `two-columns` / `three-columns` and
`section`. The helper now knows those block kinds (`tests/qa/lib/acceptance.mjs`). It still requires the
variant class on the same element as the kind class. Before the fix, 25 rendered designs read as SKIPPED.

### Finding: an old showcase keeps its old demo content

On the Umbraco 17 database, the Page Listing page had been installed by an earlier build. Its Related Content blocks
had no source page, so they listed nothing and the browser pass failed that component. The installer leaves a page
that already exists exactly as it is, by design (a customer may have edited it). Removing and reinstalling the
showcase from the Getting Started dashboard gave 44 pages, 18 media and 159 PASS. This is not a defect. It is the
step to take before demonstrating a new release on a site that has an old showcase.

### What is left for a person

`UMBFY_QA_VARIANT_GALLERY=1 npx playwright test --config tests/qa/playwright.config.mjs --trace off --no-deps
tests/qa/suites/21-variant-gallery.spec.mjs --project desktop-1440` writes
`artifacts/starter-kit/qa/variants/<project>/index.html`: one picture of every design, grouped by component. The
suite asserts only that each design rendered with a size and no console error. Whether a design looks right is the
owner's call. In this pass, the six Columns designs and a sample of six others (Pricing comparison, FAQ split,
Testimonials carousel, Map split, Countdown cards, Card Grid standard) were checked by eye, and none showed a
layout fault. That sample is not a sign-off.

## 26. Defect found by the first hosted CI run: website creation hangs with `Hosting:Debug=false` (24 December 2026)

**Fixed** (see the evidence below and the changelog); confirmed by CI on Umbraco 18 and 17 on 24–25 December 2026. The
text below is the original report.

Starter Kit QA's setup step creates the QA website with the Component Showcase. On the first run on GitHub's
runners it timed out after 10 minutes, on `windows-latest` and on Linux alike. Before that, the job had not
completed on the self-hosted runner for days (every run queued or cancelled), so this was never seen in CI.

Reproduced locally with the CI's own disposable host (`scripts/ci/Start-DisposableUmbracoHost.ps1`, Umbraco
18.4, SQLite, `blank` kit with the showcase):

| Host configuration | Result |
| --- | --- |
| `ASPNETCORE_ENVIRONMENT=Production` (CI default; `Hosting:Debug` false) | hangs: no response after 240 s |
| the same, without `Cache=Shared` in the connection string | hangs |
| `ASPNETCORE_ENVIRONMENT=Development` | 200 in 39 s, 8 pages, 2 media, showcase installed |
| `Production` with only `Umbraco__CMS__Hosting__Debug=true` | 200 in 42 s |

Where it stops: the site is imported (`Starter site … imported`) and the showcase pages are published within
5 seconds. Then the request thread sits in Microsoft.Data.Sqlite's busy wait
(`SqliteDataReader.NextResult` → `Thread.Sleep`), inside `RelationRepository.DeleteByParent`. That call comes
from `ContentRelationsUpdate.Handle(MediaSavedNotification)`, raised when `ShowcaseInstaller.InstallAsync`
disposes its scope. No other thread is in SQLite, so the write lock is held by a connection with no code
running on it, most likely a transaction left open on a second connection.

`Hosting:Debug=false` is Umbraco's normal production setting, so a production site on SQLite can likely hang
the same way when a website is created with the showcase. Not yet checked: SQL Server, Umbraco 17, and a
website created without the showcase. The CI host is not switched to Debug, which would hide the defect.

## 26. SQLite "database is locked" when a website is created — root cause fixed 2026-12-25

**Cause, measured.** On an idle disposable host, `PRAGMA data_version` changed every 5 s, and the only table that
changed was `umbracoDistributedJob`: Umbraco's distributed background-job runner. Umbraco's `ContentRelationsUpdate`
(run after every save) reads, then deletes, in a deferred transaction with no lock, so a commit by that runner in
between fails the save with `SQLITE_BUSY_SNAPSHOT` ("database is locked"); retrying in the same transaction cannot
succeed. Before the fix, on a fresh Umbraco 18 host with the QA setup (`00-setup`, website "QA Blank" plus the
Component Showcase): one run passed after a lock error in the log, the next failed with
`The site could not be created: … SQLite Error 5: 'database is locked'`, the error CI showed on #538.

**Fix.** `SqliteWriterFirstRelations` (Starter Kit) wraps that handler so its transaction starts as the writer on SQLite.

**Evidence, local, Umbraco 18, five fresh hosts in a row, CI connection string (`Default Timeout=5`):** setup passed
5 of 5 in 61–81 s each, with 0 "database is locked" entries in Umbraco's log and no retries (the test no longer
retries). Unit tests pin the wrapped handler on Umbraco 17 and 18. CI confirmation: passed.
