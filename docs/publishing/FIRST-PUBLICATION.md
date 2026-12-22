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
for p in shared hub contentguard collaboration mediaorder environmentmanager starterkit; do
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
| — | Environment Manager | — | Release candidate. Do not GA yet |
| — | Starter Kit | — | V1 checklist still open |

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
- Marketplace `DocumentationUrl` resolves. **Today Environment Manager's and Hub's do not** —
  fix or repoint before those two go public.
- `api.umbfy.com` is live and serving HTTPS. Hub hardcodes it as the default endpoint for public
  support reports and usage statistics, so it is contacted by every installation. It degrades
  gracefully, but a dead endpoint is a poor first impression.
- The release is cut from `main` (the workflow filter is a tag on `main`).

## Per-package gates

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
