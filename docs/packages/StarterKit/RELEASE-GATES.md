# Starter Kit V1 release gates: measured evidence

Evidence for the V1 release gates ([#268](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/issues/268) security,
accessibility, SEO and performance; [#265](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/issues/265)
release-candidate audit). Every figure here was produced by a command recorded next to it, so it can be re-run
and disagreed with. A gate with no measurement says so; nothing is marked passed on inference.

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
