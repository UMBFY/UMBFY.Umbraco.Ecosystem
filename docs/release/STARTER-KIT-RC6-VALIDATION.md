# Starter Kit 1.0.0-rc.6 validation

This is the validation of the package published to nuget.org on 2027-01-02 (tag `StarterKit/v1.0.0-rc.6`, commit
`0f277ed9`), installed the way a customer installs it. Every result below comes from runs on 2027-01-02 in a Linux
container (Chromium only, SQLite only). Nothing here was run in GitHub Actions.

## What was installed

Two new Umbraco sites outside the repository, restoring from nuget.org only (no local feed):

| Site | Umbraco | Resolved packages |
| --- | --- | --- |
| Umbraco 18 site | 18.4.0 | StarterKit 1.0.0-rc.6 |
| Umbraco 17 site | 17.9.0 | StarterKit 1.0.0-rc.6, Hub 1.1.1, Shared 1.2.0 |

Both started with an unattended install and `UMBFY:StarterKit:Showcase:AllOptions` on. Each ran the schema step once
(`starter-kit-component-schema-v40|starter-kit-site-builder-v66|1.0.0-rc.6`, 1,149 items created on 17) and logged no
errors.

## Results

| Check | Umbraco 18 | Umbraco 17 |
| --- | --- | --- |
| Clean install gate (`Validate-StarterKitCmsInstall.ps1`, nuget.org package): install, first website, restart | PASS | PASS |
| Upgrade gate with real content, rc.5 → rc.6, both from nuget.org (`Validate-StarterKitContentUpgrade.ps1`) | PASS | PASS |
| Browser QA pipeline (`tests/qa`, 249 tests at 1440, 768 and 390 px) | 230 passed, 3 skipped, 16 visual differences (see below) | not run |
| Component acceptance matrix | 582 passed, 0 failed, 104 skipped (see below) | not run |
| Editor round trip: open the page in the backoffice, **Save and publish**, then compare the website | 40 of 40 pages | 31 of 31 pages |
| Every header design (8) and footer design (9) at three widths | 51 of 51 | not run |
| Crawl of five starter-site websites (594 pages, 1,782 page views, 613 internal links) | 1 real defect (below) | not run |

### Editor round trip

The pages covered were the Hero Slider pages and every component's "settings and motion" page. The Card Background
and Design & Motion examples live on those pages. For each page the editor showed its blocks, **Save and publish**
returned `validate 200` and `update-and-publish 200`, and the website then rendered the same number of blocks and the
same amount of text as before. The backoffice logged no console errors.

### Header and footer designs

Each design was set on the Blank website and published. The home page was then checked at 1440, 768 and 390 px:

- the design's class is present;
- at desktop the header shows its links;
- at phone the menu button opens the menu with its links;
- the page does not scroll sideways and the browser console shows no errors.

The original designs were put back afterwards.

### Starter-site crawl

One website was created from each starter site (Agency, Blank, Consultant, Local Business, SaaS), with the every-option
showcase. Every published page was then opened as an anonymous visitor at three widths. The crawl checked each page
for:

- an HTTP status other than 200;
- console errors and failed requests to the site;
- broken images;
- sideways scrolling;
- template leftovers (`undefined`, `{{`, `NaN`, exception text);
- images without `alt`, buttons with no text, and the number of `h1` elements on real pages;
- dead internal links.

| Finding | Verdict |
| --- | --- |
| The Blank site's **Component library** page had two `h1` elements: its Hero, and the Hero Slider below it | **Defect, fixed in the pull request that adds this file.** A Hero or Hero Slider that is not the page's first block now renders `h2` at the same size. After the fix, all 69 real pages of the five starter sites have exactly one `h1` |
| "Permissions policy violation: unload is not allowed" on the Hero video pages (10 page views) | Not ours. The message comes from Vimeo's own script inside its iframe (`f.vimeocdn.com/.../vendor.module.js`) |
| "2 empty buttons" on 354 page views of the SaaS site | A false positive in the crawler. One is the header search button, named by a visually hidden "Search" label. The other is the "Book a demo" link inside the closed mega menu |

### Differences that are not rc.6 changes

- **Visual regression (16 of 249):** every failing page had exactly the baseline's dimensions, and the differences were
  only in glyph antialiasing. This container renders fonts differently from the GitHub runner that produced the
  baselines. No baseline was changed.
- **Acceptance skips (104):** 102 are the site-wide parts (header, footer, navigation, branding, breadcrumbs, social
  links, button group). These are set in the site designers, so they never appear on a showcase page. The header and
  footer check above covers them. The other 2 are agency sample designs that the showcase does not place.
- **Install gate provenance:** the gate refuses a package without the build record that `Pack-Extension.ps1` writes
  beside it. The nuget.org downloads were given a record naming their real SHA-256, nuget.org as the source, and the
  tagged commit.

## Not covered

- Safari and Firefox. This container has Chromium only; CI runs the critical journeys in all three engines.
- SQL Server. This container has none.
- The full browser QA pipeline and the starter-site crawl on Umbraco 17. On 17, the install, upgrade and editor checks
  ran.
- The live buying flow (Stripe live keys, webhook, email provider, Key Vault signing). This is owner-only, because it
  writes to production.
