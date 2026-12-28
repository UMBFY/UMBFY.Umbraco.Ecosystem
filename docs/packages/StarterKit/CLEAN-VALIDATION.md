# SK-00.1 — Clean Umbraco baseline & isolated validation

## Purpose

Provide a **reproducible, disposable** Umbraco environment for UMBFY Starter Kit installation validation:

- Fresh SQLite database per run (never the platform development DB)
- No third-party **Clean** starter kit
- No sample content / Clean document types / Clean templates
- Independent Umbraco **17** and **18** channels
- Real CMS boot (`RuntimeLevel.Run`), backoffice auth checks, and NuGet install proofs

This is **not** the official UMBFY website and does not deploy marketing content.

The package a run installs has to be the package built from the code under test; the rules that make that
provable, and the checks that prove them, are in [ARTIFACT-INTEGRITY.md](ARTIFACT-INTEGRITY.md). These hosts
start empty: what an upgrade does to a website that is already built and published is in
[UPGRADE-VALIDATION.md](UPGRADE-VALIDATION.md).

## Environment architecture

```text
tests/StarterKit/CleanHost/
  Host/            # Program + csproj templates (vanilla / installed)
  Configuration/   # Unattended-install appsettings
  Fixtures/        # Expected inventory + registration assertions
  Tests/           # Pointers to PowerShell CMS validation

scripts/
  Initialize-StarterKitTestDb.ps1   # Isolated run dirs + SQLite paths
  Run-StarterKitCleanHost.ps1       # Materialize host outside monorepo + boot
  Validate-StarterKitCmsInstall.ps1 # Orchestrates U17/U18 baseline + installed
  Validate-StarterKit-CleanInstall.ps1  # Lightweight NuGet DI/SWA smoke (separate)

artifacts/starter-kit/              # gitignored
  runs/{run-id}/
    u17/baseline|installed/
    u18/baseline|installed/
    reports/
  reports/{run-id}.json
```

Consumer hosts are generated under OS temp (`umbfy-sk001-*`) so monorepo `Directory.Build.props` / CPM do **not** leak into clean consumers. Databases and reports live under `artifacts/starter-kit/`.

## Database isolation

| Rule | Enforcement |
| --- | --- |
| Unique DB per run/channel/scenario | `umbraco-u{17\|18}-{baseline\|installed}.sqlite.db` under `artifacts/starter-kit/runs/{run-id}/` |
| No platform DB reuse | Connection string always points at the run-scoped file |
| Safe cleanup only | Scripts refuse to delete paths unless under `artifacts/starter-kit` or `*/umbfy-sk001-*` **and** a `.umbfy-starter-kit-disposable` marker is present |
| Parallel runs | Distinct `run-id` + random HTTP ports |

Credentials come from test-only env vars (never hardcoded into committed config):

| Variable | Default (local/CI fallback) |
| --- | --- |
| `UMBFY_SK001_ADMIN_EMAIL` | `admin@local.test` |
| `UMBFY_SK001_ADMIN_PASSWORD` | CI secret or local fallback password |
| `UMBFY_SK001_ADMIN_NAME` | `Administrator` |

## Commands

### Fresh database allocation

```powershell
.\scripts\Initialize-StarterKitTestDb.ps1 -Channel 18 -Scenario baseline
.\scripts\Initialize-StarterKitTestDb.ps1 -Channel 17 -Scenario installed -RunId <same-run-id>
```

### Pack + local NuGet feed workflow

```powershell
.\scripts\Pack-Extension.ps1 -Name Shared
.\scripts\Pack-Extension.ps1 -Name StarterKit
.\scripts\Validate-Package.ps1 -Name StarterKit
```

`Run-StarterKitCleanHost.ps1` copies the Starter Kit + Shared nupkgs into an isolated `local-feed` and generates a consumer `nuget.config` with `<clear />` + nuget.org.

It then **drops the matching entries from the NuGet global packages folder** (`Clear-UmbfyGlobalPackageCache`), and
only those: NuGet prefers a package it has already extracted there over one in a local feed, so a rebuild packed
under a version that was validated before would be silently ignored and the run would test the older binaries — a
PASS proving nothing about the change in hand. Everything else, Umbraco included, stays cached, so restores stay
fast. If it cannot find the global packages folder it says so and carries on; check the stamp in that case.

A run is only evidence for the code you packed. Confirm it with the schema stamp:

```bash
sqlite3 artifacts/starter-kit/runs/<runId>/u18/installed/db/umbraco-u18-installed.sqlite.db \
  "select value from umbracoKeyValue where key = 'UMBFY.StarterKit.SchemaStamp'"
```

### Full CMS validation (Umbraco 17 + 18)

```powershell
$env:UMBFY_SK001_ADMIN_PASSWORD = '…'   # required in CI via secret
.\scripts\Validate-StarterKitCmsInstall.ps1 -UmbracoMajor Both
```

Per channel the script:

1. Provisions a fresh SQLite DB
2. Boots vanilla Umbraco → `RuntimeLevel.Run`
3. Verifies backoffice auth / shell reachability
4. Asserts no Clean document types/templates/content
5. Installs `UMBFY.Umbraco.StarterKit` into a new host + fresh DB
6. Verifies theme registry, text-section component, static web assets / manifests
7. Restarts against the same DB (persistence)
8. Writes JSON reports under `artifacts/starter-kit/`

### NuGet smoke only (not a CMS proof)

```powershell
.\scripts\Validate-StarterKit-CleanInstall.ps1 -UmbracoMajor Both
```

Reports separately from CMS installation. A green smoke test alone is **not** SK-00.1 PASS.

### Safe reset

```powershell
# Only removes disposable Starter Kit runs (marker required)
Remove-Item -Recurse -Force .\artifacts\starter-kit\runs\<run-id>
# Temp hosts
Remove-Item -Recurse -Force $env:TEMP\umbfy-sk001-*
```

Never delete `src/Platform/UMBFY.Umbraco.Web/umbraco/Data/` or other development databases as part of Starter Kit validation.

## What SK-00 verifies today

| Check | Vanilla | With Starter Kit NuGet |
| --- | --- | --- |
| Unattended install + `RuntimeLevel.Run` | Yes | Yes |
| Backoffice auth / shell | Yes | Yes |
| No Clean schema/content | Yes | Yes |
| Theme registry + neutral theme | — | Yes |
| Text-section component | — | Yes |
| App_Plugins JS + `umbraco-package.json` | — | Yes |
| Restart persistence | Yes | Yes |
| Packed artifact matches the working tree | Yes | Yes |
| Component schema install completes | — | Yes |
| Core Element/Document Types present after install | — | Yes |
| Header, hero and footer render | — | Yes |

### Which artifact a run installed (#266)

A clean-host run is only evidence if it installed the package built from the code under test. The launcher
used to take the newest nupkg in `artifacts/packages/StarterKit` and fail only when there was none, so a run
could pass against an artifact packed days earlier under the same version — and report that older build's
schema stamp as if it were current.

`Pack-Extension.ps1` now writes `<package>.nupkg.build.json` beside each nupkg: its SHA-256, the commit, and
a `sourceId` that is the committed tree of the package's directory plus a digest of any uncommitted change to
it. `Resolve-UmbfyPackedArtifact` (in `scripts/common.ps1`) compares that against the working tree and packs
again when they differ; with `-FailClosed` it refuses to run instead. Shared and Hub go through the same
resolver, so a run cannot install last week's dependency against this week's package. The run's aggregate
report carries the artifact's version, hash, `sourceId` and build time under `packageArtifact`.

### Why the inventory is read twice

The first inventory read happens as soon as the runtime answers, and the package's schema install can still
be running then. A run once reported zero document types on Umbraco 17 and 88 on 18 while both databases
actually held the full set, and nothing failed: the assertions that read the inventory sat behind checks for
a `/__umbfy/validation/starter-kit` response shape the clean host does not produce, so they never ran.

The installed scenario now drives the install to completion through
`/__umbfy/validation/foundation-components/smoke` — the one endpoint that calls `EnsureInstalledAsync` and
reports the result — asserts the header, hero and footer rendered, then re-reads the inventory and requires
the aliases in `Fixtures/expected-installed.json` (`requiredDocumentTypeAliases`, `minDocumentTypeCount`).
Both channels now report 143 document types and `starter-kit-component-schema-v19`.

### Browser evidence for the first-website journey (#266)

`scripts/sk-first-website.mjs` drives the journey a real first install takes, against a host that installed
the package from NuGet and nothing else: sign in, create a website from the Starter Sites dashboard, create a
second website beside it, edit the home page, publish, and see the change on the front end.

```bash
# the clean host must be HTTPS: the backoffice OpenIddict endpoint refuses plain HTTP, so an http host can
# report RuntimeLevel.Run and still be unable to log anyone in
pwsh scripts/Initialize-StarterKitTestDb.ps1 -Channel 18 -Scenario installed -RunId web-evidence
pwsh scripts/Run-StarterKitCleanHost.ps1 -Channel 18 -Scenario installed -RunId web-evidence -Urls https://127.0.0.1:52443
```

```bash
UMBFY_BO_USER=... UMBFY_BO_PASSWORD=... node scripts/sk-first-website.mjs   --base https://127.0.0.1:52443 --out artifacts/starter-kit/web/u18 --label u18
```

Restart the host on the same database and run it again with `--verify-only`: that pass asserts the two
websites, the published edit in the front end's `<title>` and every shown image, without creating anything.
Each run writes `<label>.json` and a screenshot per step under `--out` (gitignored).

Two things the script knows that a hand-written check would get wrong. The Starter Sites dashboard shows
only a spinner while an import runs, so it waits for the site to appear at the tree root rather than for a
message. And the footer carries a light/dark logo pair whose hidden half never finishes decoding, so the
image check counts only the images the visitor is shown.

### The whole journey in one command (#266)

`scripts/Validate-StarterKitFreshInstall.ps1` runs the steps above end to end on one channel:
1. install over HTTPS into a disposable host with its own SQLite database;
2. prove the artifact (sha256 and the tree it was packed from);
3. run the first-website journey;
4. restart on the same database;
5. run `--verify-only`.

With `-DependenciesFromNuGetOrg`, Shared and Hub are restored from nuget.org, as a customer's install does now that both are published. Only the Starter Kit comes from the local feed: a package source mapping ensures that, and every cached copy of Shared and Hub is dropped first. The run fails unless NuGet recorded `https://api.nuget.org/` as their source.

```bash
UMBFY_SK001_ADMIN_PASSWORD=... pwsh scripts/Validate-StarterKitFreshInstall.ps1 -Channel 18 -DependenciesFromNuGetOrg
UMBFY_SK001_ADMIN_PASSWORD=... pwsh scripts/Validate-StarterKitFreshInstall.ps1 -Channel 17 -DependenciesFromNuGetOrg
```

`-NupkgPath` installs a given build instead of the one packed from this working tree. Evidence, including `summary.json`, the host logs and a screenshot per browser step, goes to `artifacts/starter-kit/fresh-install/<run>` (gitignored). `host-meta.json` now lists every UMBFY package the host restored, with its version, its source and NuGet's content hash.

## Beyond the clean install (0.26)

The clean-install validation stays deliberately small: package, schema, assets and restart on an empty site.
What the "pending" list here used to cover is now in the package and validated elsewhere:

| Item | Where it is now |
| --- | --- |
| Document types, page templates, Block Grid compositions | Site Builder (SK-07.5) and Global Configuration (SK-08.4.7); installed automatically, audited in [SCHEMA-AUDIT.md](./SCHEMA-AUDIT.md) |
| Demo content tree | Starter Sites: five complete kits, one click each ([STARTER-SITES.md](./STARTER-SITES.md)) |
| Backoffice browser automation | `scripts/sk-backoffice-gallery.mjs`: opens every UMBFY editor on an imported kit (see [TESTING.md](./TESTING.md)) |
| Corporate package | Still planned as SK-08-CORP (contract only) |

## Troubleshooting

| Symptom | Likely cause | Action |
| --- | --- | --- |
| Host never reaches `Run` | Restore/build failed or unattended credentials rejected | Inspect `artifacts/starter-kit/runs/.../host.log` + `host.err.log` |
| `NU1101` Starter Kit | Package not packed / feed missing | Pack Shared + StarterKit; re-run |
| Run passes but the schema is the previous one | A cached package of the same version was restored | The run now drops those cache entries itself; if the warning about the global packages folder appeared, clear `~/.nuget/packages/umbfy.umbraco.*/<version>` and re-run |
| `503 (Service Unavailable)` from the login endpoint | The first-start schema install is still running: the runtime reports `Run` long before the install finishes, and the install's own budget used to be shared with the runtime probe | The gate waits up to `-InstallTimeoutSeconds` (default 900) and reports how long it waited; raise it on a slow machine, and read the failure text, which now gives the elapsed time |
| Cleanup refused | Path not disposable / missing marker | Only delete under `artifacts/starter-kit` or `umbfy-sk001-*` |
| Clean aliases detected | Third-party Clean still referenced | Ensure Web host has no `Clean` PackageReference |

## Expected evidence

- Aggregate report: `artifacts/starter-kit/reports/{run-id}.json`
- Per-scenario JSON under `artifacts/starter-kit/runs/{run-id}/reports/`
- CI artifact upload: `starter-kit-cms-validation`
- Architecture tests: validation host must not reference `Clean`
