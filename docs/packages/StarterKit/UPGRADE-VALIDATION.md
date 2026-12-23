# Upgrading a site that is already live

The clean-host checks in [CLEAN-VALIDATION.md](CLEAN-VALIDATION.md) install into an empty database. This one
answers the question an agency actually asks before it takes a package update: *what happens to a website that
is already built, published and being edited?*

ADR-0011 promises an additive schema — fixed GUID keys, `EnsureMissingPropertiesAsync`, nothing deleted on
upgrade. This is how that promise is tested against real content, on both Umbraco channels (#266).

## What the run does

```bash
# the build the customer is on
git worktree add /tmp/sk-old <commit>
cd /tmp/sk-old && ln -s <repo>/node_modules node_modules
pwsh -NoProfile -File scripts/Pack-Extension.ps1 -Name StarterKit -Version 0.100.0

# the upgrade, on a disposable host
pwsh -NoProfile -File scripts/Validate-StarterKitContentUpgrade.ps1 \
  -Channel 18 -FromNupkg artifacts/starter-kit/upgrade-from/UMBFY.Umbraco.StarterKit.0.100.0.nupkg
```

1. The earlier Starter Kit is installed into a disposable host **over HTTPS**, so the backoffice can actually
   be signed in to — an HTTP host reports `RuntimeLevel.Run` and still refuses every sign-in, because the
   OpenIddict endpoint will not issue a token over plain HTTP.
2. A website is created through the same API the Starter Sites dashboard calls, the page under test is
   published, and then edited again and saved — so it carries **unpublished changes** and a version history.
   A snapshot records every document, the draft, the published front end and the version count.
3. The host is stopped. The current build is installed **over the same database** and the host starts again.
4. The run then proves, in this order: the schema stamp moved on and the package recorded a successful
   upgrade; no document type and no property was removed; every website is still there; every document
   survived; the unpublished edit survived; the front end still serves the *published* version, not the
   draft; the version history survived; and the page can still be **rolled back** to a version that predates
   the upgrade.

Evidence lands in `artifacts/starter-kit/upgrade/<run>/`: `report.json`, the inventory before and after, the
host logs, and screenshots of the content tree before the upgrade, after it, and after the rollback.

Credentials come from `UMBFY_SK001_ADMIN_EMAIL` / `UMBFY_SK001_ADMIN_PASSWORD` and are never written to the
report. Nothing outside `artifacts/starter-kit` and the host's own disposable scratch is touched, and no
development or production database is opened.

## Last run: 0.104.0 → 0.105.0

Umbraco **18.4.0** and **17.9.0**, 23 December 2026, branch `feature/starterkit-0.105.0` (`f2f51f69` plus the
harness fixes below). **From** `0.104.0` packed with `scripts/Pack-Extension.ps1` at the commit that cut it
(`0a8fac85`, `site-builder-v59`, component `v19`); **to** `0.105.0` packed from this branch (source
`75a268f6…:clean`). Local runs, not GitHub CI.

| What | Umbraco 18.4.0 | Umbraco 17.9.0 |
| --- | --- | --- |
| Schema stamp | `component-v19\|site-builder-v59\|0.104.0` → `component-v40\|site-builder-v61\|0.105.0` | same |
| The package's own record | `"Success":true` | `"Success":true` |
| Document types | 143 before, 144 after, **none removed** | same |
| Properties | **25 added, none removed** | same |
| Websites | 2 Starter Kit websites (plus Global Configuration), all there after | same |
| Every document | 121 of 121 survived | same |
| Unpublished edit, published front end, version history, rollback | PASS | PASS |
| **The untouched website's home page** | **FAIL: 13045 → 12588 bytes** | **FAIL: 13065 → 12608 bytes** |

**8 of 9 steps pass on each channel; the content pass is 6 of 7.** The one failure is the multisite isolation
step, and the saved before/after pages (`content/home-<key>-before.html` / `-after.html`) show what changed on
the website nobody touched. On both channels the diff is exactly two package changes and nothing else:

- the footer credit (`<p class="umbfy-footer__credit">…`), on by default for existing sites at the owner's
  decision (PR #493);
- the script tags: nine per-feature scripts replaced by `umbfy-back-to-top.js` and the `umbfy-enhance.js` loader
  (PR #490).

No document, value or published version of that website changed. **Open owner decision:** the step requires
the same bytes from an untouched website, which any release that changes package markup will fail. Either keep
it (and treat every rendering change as needing sign-off) or compare the website's content (documents, published
values, status and address) and report the markup diff as evidence. The step was **not** relaxed here.

### Harness fixes in this run

Isolation had never been measured between two real websites. The "other website" in every earlier run was
the package's **Global Configuration** root, which has no page: the step compared a 404 page, whose markup
happened not to change between 0.103.0 and 0.104.0. Now:

- only roots the Starter Kit reports as websites (`getting-started`) are compared;
- the seed creates a second website (Northwind Bakery) beside the edited one;
- a home page that differs is saved before and after, so the evidence shows the diff, not only two lengths;
- the backoffice is reloaded for a fresh token after the first website is created (a SQLite import can outlast
  the token), and the content script runs with a 1 MB HTTP header limit, because creating a website returns
  every published page in Umbraco's notification header and two websites exceed Node's 16 KB default.

## Previous run: 0.103.0 → 0.104.0

Umbraco **18.4.0** and **17.9.0**, 21 December 2026, branch `feature/starterkit-v1-final-qa`
(`28cae3fb`, package source tree `b367deae…:clean`), upgrading `0.103.0` (Starter Kit schema
`site-builder-v51`) to `0.104.0` (`site-builder-v59`). **9 of 9 steps passed on each channel**, and the
content pass inside them is 7 of 7 on each.

| What | Result |
| --- | --- |
| Schema stamp | `…site-builder-v51\|0.103.0…` → `…site-builder-v59\|0.104.0…` |
| The package's own record | `{"Success":true}` on both channels |
| Document types | 141 before, 143 after, **none removed** |
| Properties | **11 added, none removed** |
| Websites | 2 content roots before and after |
| Every document | survived; none of the seeded documents lost |
| **Every other website** | **same documents, and its home page served the same bytes from the same address** |
| Unpublished edit | survived (page name and `metaDescription`) |
| Published front end | 200, still the published version, no draft text |
| Version history | 2 versions, unchanged |
| Rollback to a pre-upgrade version | restored the page |

### Multisite isolation (#266)

> **Correction (23 December 2026):** this run's second "website" was the Global Configuration root, a 404
> page, so isolation between two real websites was not shown here. See the 0.104.0 → 0.105.0 run above.

New in this run. One database holds several websites, so the run now snapshots **every** website — the
documents under it and what its home page serves — before the upgrade and compares afterwards. A website that
does not hold the edited page must come through byte-identical: an agency's second client cannot see their
site move because the first one was upgraded. The step fails if the seed leaves fewer than two websites, so a
run that cannot show isolation reports that rather than passing quietly.

### What this run does not cover

- **Culture-specific values.** The Starter Kit's document types do not vary by culture yet, so there is no
  variant value to migrate. Open until they do.
- **A customer's own Razor override.** It cannot be shown here: `Run-StarterKitCleanHost.ps1` deletes and
  rebuilds the host project on every start, so a file added to it is removed by the harness, not by the
  upgrade. Measuring it here would measure the harness. What a package *can* do to a consumer's project is a
  property of the package, and that is checked where it can be proven — see
  [ARTIFACT-INTEGRITY.md](./ARTIFACT-INTEGRITY.md): the artifact ships no `content/` or `contentFiles/`
  entry, no build file with a target that runs in the consumer's build, and no loose `.cshtml`. With none of
  those, there is nothing in the package that could reach a file of the customer's own.
