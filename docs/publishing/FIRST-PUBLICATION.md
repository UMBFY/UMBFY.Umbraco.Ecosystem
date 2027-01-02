# First publication to nuget.org

The one-time sequence for taking the UMBFY packages public. Tag mechanics are in
[RELEASING.md](RELEASING.md); this is the **order**, and why it cannot be changed.

> Tagging and publishing are the owner's actions (`harikrishna43`). Nothing here should be
> automated away: each step is a decision.

## Why there is an order

Every extension declares a dependency on **Shared** and **Hub**:

```xml
<dependency id="UMBFY.Umbraco.Hub"    version="[1.0.0,2.0.0)" />
<dependency id="UMBFY.Umbraco.Shared" version="[1.1.0,2.0.0)" />
```

(`Pack-Extension.ps1` rewrites the ProjectReference minimums into those ranges;
`Validate-Package.ps1` fails the release if they come out wrong.)

If an extension is published before the versions it needs, every customer's `dotnet add package`
fails with an unresolvable dependency. `Validate-ReleaseDependencies.ps1` runs in the release
workflow and checks nuget.org for exactly this, so publishing out of order **fails the release**
rather than shipping something broken — but it costs you a burnt version number, because
nuget.org does not allow re-uploading the same id and version.

## Check what is already public

```bash
for p in shared hub contentguard collaboration mediaorder sitetransfer starterkit; do
  printf '%-20s ' "$p"
  curl -s "https://api.nuget.org/v3-flatcontainer/umbfy.umbraco.$p/index.json" | head -c 200; echo
done
```

A 404 means never published. Compare each against the `<Version>` in its `.csproj`.

## The order

| # | Package | Tag | Why here |
| --- | --- | --- | --- |
| 1 | Shared | `Shared/v1.1.0` | Hub and every extension need it. `1.0.0` is public; `1.1.0` is not |
| 2 | Hub | `Hub/v1.0.0` | Every extension depends on it. Never published |
| 3 | Content Guard | `ContentGuard/v1.1.0` | **Gate first** — see below |
| 4 | Collaboration | `Collaboration/v1.1.0` | |
| 5 | Media Order | `MediaOrder/v2.0.0` | 0.1.1 → 2.0.0 is a large jump; see below |
| — | Site Transfer | — | Release candidate. Do not GA yet |
| 6 | Starter Kit | `StarterKit/v1.0.0-rc.6` | Needs **Shared 1.2.0** (`Shared/v1.2.0`) and **Hub 1.1.1** (`Hub/v1.1.1`) public first: its nuspec asks for `[1.2.0,2.0.0)` and `[1.1.1,2.0.0)`. Both are on nuget.org already. Package checks for 1.0.0-rc.4 below. (rc.1, rc.2 and rc.3 are on nuget.org as pre-releases; rc.4 carries the fixes from the every-option visual pass) |

> **Open before the first publication:** the licence each package ships under. An MIT grant on a published
> version cannot be withdrawn for that version, and three packages gate paid features from inside MIT-licensed
> code. See [LICENCE-DECISION.md](./LICENCE-DECISION.md). This applies to Shared and Hub as well, which are first
> in the publish order.

### Checked on 2026-12-21 (`feature/starterkit-v1-final-qa`)

| Package | Version in `.csproj` | Packs | `Validate-Package.ps1` | `Validate-ReleaseDependencies.ps1` |
| --- | --- | --- | --- | --- |
| Shared | 1.1.0 | yes, source id `17e97cb5…:clean` | VALID | OK — it depends on nothing |
| Hub | 1.0.0 | yes, source id `a42cff41…:clean` | VALID | fails until Shared 1.1.0 is public, as the order predicts |
| Starter Kit | 0.103.0 | yes | VALID | fails until both are public |

Re-checked after the `0.104.0` bump, same branch:

| Package | Version in `.csproj` | Packs | `Validate-Package.ps1` | `Validate-ReleaseDependencies.ps1` |
| --- | --- | --- | --- | --- |
| Starter Kit | 0.104.0 | yes, source id `c721dab9…:clean` | VALID | fails with the same 2 issues until Shared 1.1.0 and Hub 1.0.0 are public |

### Pre-flight for Shared and Hub, 2026-12-23 (`develop` `64052cdd` + the test fix in the same PR)

Local runs on Linux, not GitHub CI. Nothing was tagged or published.

| Check | Result |
| --- | --- |
| `scripts/verify.sh --all`, Umbraco 18 and 17 | Every project passes on both channels once Redis and SQL Server are running (Collaboration 132 + 18, Ecosystem Infrastructure 96: those 30 tests need them and fail without). One real failure fixed in this PR: the Starter Kit Umbraco 17 compatibility test still expected 37 property editors; the catalogue has 42 |
| Shared `1.1.0` | Packs (source `73d2105d…:clean`, SHA-256 `3D68FB8C…`); `Validate-Package.ps1` VALID; `Validate-ReleaseDependencies.ps1` OK (depends on nothing from UMBFY) |
| Hub `1.0.0` | Packs (source `271b8832…:clean`, SHA-256 `AD0EA6B4…`); `Validate-Package.ps1` VALID; `Validate-ReleaseDependencies.ps1` fails only on `UMBFY.Umbraco.Shared [1.1.0,2.0.0)`, as the order predicts |
| Clean install from the two nupkgs | A plain Umbraco **18.4.0** and **17.9.0** site with only `UMBFY.Umbraco.Hub 1.0.0` added (UMBFY packages from a local feed holding just these two, everything else from nuget.org) restores Hub 1.0.0 and Shared 1.1.0, builds, installs unattended and starts with no errors |
| Hub in the backoffice, both channels | The **UMBFY** section is granted to Administrators on its own and shows in the header; Dashboard, Packages, Settings and Support render (Hub lists itself, "Everything looks good", the opt-in statistics prompt, "Not connected"). No UMBFY endpoint returned an error. The only console errors (`[UmbAuthClient] Token request failed: 400`) appear on Umbraco's own Content section too: Umbraco's token refresh on a hard reload over plain HTTP, not Hub |
| Hub's endpoints | `POST https://api.umbfy.com/api/v1/public/usage` and `/support-reports` answer (400 to an empty body, so the routes exist); `https://docs.umbfy.com/` 200 |

Not covered here: GitHub CI and the release workflow itself (it runs on the tag), and Hub connected to a real UMBFY
account. `main` is 226 commits behind `develop`; the tags must be cut on `main` after the owner merges.

Until 2026-12-21 the dependency gate would **not** have caught the Shared case: its nuget.org check only
asserted that the package id existed, so `Shared 1.0.0` against the declared range `[1.1.0,2.0.0)` was reported
as `FOUND` and the gate passed. It now compares the published versions against the declared range, which is what
makes the order above enforceable rather than advisory. See
[Starter Kit RELEASE-GATES.md](../packages/StarterKit/RELEASE-GATES.md).

Wait for each release to appear on nuget.org before tagging the next. Indexing is usually a
minute or two; `Validate-ReleaseDependencies.ps1` reads the live feed, so going early just fails.

## Before you tag anything

- `scripts/verify.sh` passes on `develop` (Umbraco 18 **and** 17).
- The version in the `.csproj` matches the tag you are about to push.
- `CHANGELOG.md` for that package describes the release.
- Marketplace `DocumentationUrl` resolves. **Today Site Transfer's and Hub's do not** —
  fix or repoint before those two go public.
- `api.umbfy.com` is live and serving HTTPS. Hub hardcodes it as the default endpoint for public
  support reports and usage statistics, so it is contacted by every installation. It degrades
  gracefully, but a dead endpoint is a poor first impression.
- The release is cut from `main` (the workflow filter is a tag on `main`).

### Starter Kit 1.0.0-rc.6, 2027-01-02 (`release/starterkit-1.0.0-rc.6`)

The last release candidate before 1.0.0: rc.5 with the Hero Slider and Card Background (PR 674), Section style precedence (PR 649, ADR-0034), the brand package icon (PRs 659 and 661) and the Design & Motion, Hero background and readability fixes. Schema stamp v63 to v66, additive. Release notes: `src/Extensions/StarterKit/docs/RELEASE-NOTES-v1.0.0-rc.6.md`.

### Starter Kit 1.0.0-rc.5, 2026-12-30 (`release/starterkit-1.0.0-rc.5`)

rc.4 with the fixes from the designer hand checks (PRs 630 and 634: Inverted look on a block with its own background, tablet columns, dark mode logo and margins, dark headers, centred logo, Brand footer button, section previews) and the fresh-install Description race (PR 637). Release notes: `src/Extensions/StarterKit/docs/RELEASE-NOTES-v1.0.0-rc.5.md`.

### Starter Kit 1.0.0-rc.4, 2026-12-30 (`release/starterkit-1.0.0-rc.4`)

rc.3 with the fixes from the option checks of 2026-12-29 (PRs 618, 621 and 625): Countdown Units choices, Header Split, icons and Map on Brand bands, Pricing and Countdown on phones, Showcase images, Inverted look, Grid Layout on phones, CTA Banner text. Same Shared and Hub requirements as rc.3, both on nuget.org, so `StarterKit/v1.0.0-rc.4` can be tagged on `main` as soon as this is merged there. The Countdown Units data type is reconciled on upgrade: the schema step re-runs because the version changes.

### Starter Kit 1.0.0-rc.3, 2026-12-29 (`release/starterkit-1.0.0-rc.3`)

rc.2 with the Hub requirement raised to `[1.1.1,2.0.0)`, so a new install gets the Hub that shows the login images under `dotnet run`. No Starter Kit code or schema change. Tag `StarterKit/v1.0.0-rc.3` only after `Hub/v1.1.1` is on nuget.org.


### Starter Kit 1.0.0-rc.2, 2026-12-28 (`release/starterkit-1.0.0-rc.2`)

rc.1 plus the UMBFY backoffice branding (#581), the theme dropdown storage fix (#586) and the design-switch confirmation (#587). Shared 1.2.0 and Hub 1.1.0 are on nuget.org now. Checks re-run on `develop` `8d83768a` (with #586 and #587).

| Check | Result |
| --- | --- |
| `Pack-Extension.ps1 -Name StarterKit` | packs `1.0.0-rc.2` (2536 tests in Release pass first), nupkg 2.52 MB; dependencies Hub `[1.1.0,2.0.0)`, Shared `[1.2.0,2.0.0)` |
| `Validate-Package.ps1` | VALID |
| `Validate-StarterKitArtifactIntegrity.ps1 -SkipRepack` | PASS |
| `Validate-ReleaseDependencies.ps1` | OK: both dependencies are on nuget.org |

### Starter Kit 1.0.0-rc.1, 2026-12-28 (`release/starterkit-1.0.0-rc.1`)

| Check | Result |
| --- | --- |
| `Pack-Extension.ps1 -Name StarterKit -Version 1.0.0-rc.1` | packs (tests in Release pass first), nupkg 2.52 MB; dependencies rewritten to Hub `[1.1.0,2.0.0)`, Shared `[1.2.0,2.0.0)` |
| `Validate-Package.ps1` | VALID |
| `Validate-StarterKitArtifactIntegrity.ps1 -SkipRepack` | 15 of 15 PASS |
| `Validate-StarterKitAdvisories.ps1` | PASS on Umbraco 17 and 18: installing the kit adds no advisory |
| `Validate-ReleaseDependencies.ps1` | fails, as the order predicts: nuget.org has Shared 1.0.0/1.1.0 and Hub 1.0.0 only. Publish `Shared/v1.2.0`, then `Hub/v1.1.0`, then tag `StarterKit/v1.0.0-rc.1` |

### Starter Kit, 2026-12-24 (`develop` `5011d9e0`, version 0.105.0)

Shared 1.1.0 and Hub 1.0.0 are on nuget.org, so the dependency check now passes.

| Check | Result |
| --- | --- |
| `Pack-Extension.ps1 -Name StarterKit` | packs, source id `81d5498e…:clean`, nupkg 2.40 MB |
| `Validate-Package.ps1 -Name StarterKit` | VALID |
| `Validate-ReleaseDependencies.ps1` | OK: Shared `[1.1.0,2.0.0)` → 1.1.0, Hub `[1.0.0,2.0.0)` → 1.0.0 on nuget.org |
| `Validate-StarterKitArtifactIntegrity.ps1` | PASS: no `content/` files, no build target runs in the consumer, views compiled in |
| `Validate-StarterKitAdvisories.ps1` | PASS: installing the kit adds no advisory on Umbraco 18 |
| Metadata | commercial licence file with acceptance required, icon, README, CHANGELOG, release notes and project URL; Umbraco `[17.0.0, 19.0.0)` |
| Marketplace listing | `umbraco-marketplace.json` counts match the code: 36 components, 186 variants, 42 property editors |

Fixed in the same check: the package shipped 73 source maps (1.8 MB), which carry the TypeScript source of a
commercial package. The client now builds without them, as Hub and the other paid packages do, and
`Validate-Package.ps1` fails a Starter Kit package that contains one.

## Per-package gates

**Starter Kit — 0.106.0.** The version carries the multilingual option (ADR-0023), versioned asset URLs, the
sitemap fix and the package without source maps; the check above was on 0.105.0, so re-run `Pack-Extension.ps1`
and `Validate-Package.ps1` on the tagged commit (the release workflow does). It is commercial (`LICENSE-COMMERCIAL.txt`, acceptance required):
check the licence text is final before the first version goes public, as for Content Guard below.

**Content Guard — close the licence gate before publishing.** Entitlements are capability-based
(`ContentGuardEntitlementPolicy`); confirm the Free/Professional/Agency split is the one you want
to sell. Publishing a version ungated is **irreversible for that version**: nuget.org does not
allow deleting a release, so customers can pin it forever.

**Media Order — 0.1.1 → 2.0.0.** Anyone on 0.1.x gets a major jump. Confirm the upgrade notes in
its `CHANGELOG.md` cover the migration, and that the `umbfyMediaOrder*` tables are created on a
real upgrade, not only a fresh install.

**Collaboration — no licensing.** It ships free. That is deliberate; just be sure it is intended.

## After each publish

1. Install it into a throwaway project from nuget.org — **not** the monorepo. The monorepo uses
   `ProjectReference`, so it proves the code compiles, not that the package resolves:

```bash
dotnet new web -o /tmp/umbfy-install-check && cd /tmp/umbfy-install-check && dotnet add package UMBFY.Umbraco.ContentGuard
```

2. Start the site, confirm the **UMBFY** section appears once the section is granted to a user
   group, and that the package is listed in Hub.
3. Check the Marketplace listing renders and its documentation link resolves.

## Rollback

There isn't one, in the usual sense. nuget.org does not permit deleting a published version; you
can **unlist** it (hidden from search, still restorable by exact version) and **deprecate** it with
a pointer to the replacement. So the real rollback is *publish a fix as a new patch*.

This is why the pre-flight above matters more than it would in a deployable system: a mistake in a
package version is permanent and public.

## If a release fails mid-sequence

- **`Validate-ReleaseDependencies.ps1` failed** — a dependency is not on nuget.org yet. Publish it,
  then re-tag this package with a **new patch version**; the failed version number is spent.
- **`Validate-Package.ps1` failed on dependency ranges** — the nuspec rewrite did not apply. Check
  `scripts/common.ps1` ranges still match `Directory.Build.targets`. Nothing was published.
- **Push succeeded, package is wrong** — unlist and deprecate, then publish a patch. Do not attempt
  to replace the version.
