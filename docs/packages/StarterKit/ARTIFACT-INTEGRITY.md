# Artifact integrity

Installation evidence is only evidence if the package the host installed is the package built from the code
under test. A clean-host run that quietly installs yesterday's nupkg, or one NuGet kept in its global cache,
proves nothing. These are the rules that make a run's evidence attributable, and the checks that prove them.

Related: [CLEAN-VALIDATION.md](CLEAN-VALIDATION.md) (the disposable hosts themselves), issue #266.

## What identifies a package

Every pack writes a provenance sidecar beside the nupkg, `<nupkg>.build.json`:

```json
{
  "packageId": "UMBFY.Umbraco.StarterKit",
  "nupkg": "UMBFY.Umbraco.StarterKit.0.106.0.nupkg",
  "sha256": "…",
  "sourceId": "<tree>:<dirty>",
  "commit": "…",
  "builtUtc": "…"
}
```

| Field | What it fixes |
| --- | --- |
| `sha256` | The bytes of the nupkg. A file that no longer hashes to this is not the artifact that was packed. |
| `sourceId` | `Get-UmbfyPackageSourceId`: the git tree of `src/Extensions/<Name>` plus a digest of every staged, unstaged and untracked change under it. Content, not timestamps, so a fresh clone does not force a pack and an edited file cannot pass as the packed one. Files git ignores are left out: they are not packed either. The client bundle is covered because `Pack-Extension.ps1` rebuilds it from `Client/src`, which is tracked. |
| `commit` | The commit the pack ran on, for the report. |

`Resolve-UmbfyPackedArtifact -Name StarterKit` returns the artifact that matches the working tree, packing
again when it does not. With `-FailClosed` it throws instead — a gate asked to *verify* an artifact must not
pack over the thing it was asked to check.

## The rules

1. **The artifact matches the source.** `sourceId` equals the working tree's identity, `sha256` equals the
   file's own hash.
2. **Fail closed.** No sidecar, a sidecar from another source, or a file that has changed since it was packed
   all stop the run with a message naming the mismatch. Identity that cannot be established is a failure, not
   a warning.
3. **Packing again restores identity**, and the new sidecar matches the new bytes.
4. **The local feed beats the NuGet cache.** NuGet prefers a package it has already extracted under the same
   id and version, so the run drops exactly the ids and versions its feed carries, and nothing else.
5. **The package writes nothing into the project it is installed in.** A NuGet package can only put a file
   in a consumer's project through `content/`, `contentFiles/` or an MSBuild target under `build/`. The
   artifact is opened and refused if it carries any of them, or a loose `.cshtml`. This is what backs "never
   overwrite customer-owned Razor files" (#266): a customer's override cannot be tested on a disposable host,
   whose project is rebuilt on every start, but a package that ships nothing able to reach their project
   cannot touch it. Every Razor class library carries the SDK's static-web-asset props, which declare items
   and properties; what would run is a `<Target>`, so that is the thing refused.
6. **A restart names its artifact.** A host that reuses the scratch it already built reads the provenance that
   travelled into its feed, so a restart's evidence names the same build and the validator fails if it does
   not. `-AllowUnidentifiedPackage` is the deliberate exception, for validating a published nupkg that has no
   sidecar.

## Proving them

```bash
pwsh -NoProfile -File scripts/Validate-StarterKitArtifactIntegrity.ps1
```

Sixteen checks, seconds each except the repack (`-SkipRepack` leaves that one out). The report lands in
`artifacts/starter-kit/integrity/<run>.json` with the commit, source id and the artifact's hash, and the
script exits non-zero if any check fails.

| Check | Rule |
| --- | --- |
| `source-identity-names-the-committed-tree` | 1 |
| `source-identity-sees-an-untracked-file` | 1 |
| `source-identity-sees-an-edited-file` | 1 |
| `source-identity-is-stable` | 1 |
| `artifact-is-packed-from-the-working-tree` | 1 |
| `artifact-sha256-matches-its-bytes` | 1 |
| `artifact-names-a-commit-in-this-history` | 1 |
| `fail-closed-when-the-source-moved-on` | 2 |
| `fail-closed-when-the-file-changed` | 2 |
| `fail-closed-without-provenance` | 2 |
| `repack-restores-identity` | 3 |
| `the-package-ships-no-content-files` | 5 |
| `no-build-file-runs-in-the-consumer-build` | 5 |
| `views-ship-inside-the-library` | 5 |
| `cache-isolation-drops-the-feed-packages` | 4 |
| `cache-isolation-keeps-everything-else` | 4 |
| `the-artifact-could-be-packed-and-inspected` | recorded only when packing or inspection threw, so the report is still written |

Rule 6 and the `-NupkgPath` path are proven by the clean-host run, which boots a host on the artifact and
then restarts it:

```bash
pwsh -NoProfile -File scripts/Validate-StarterKitCmsInstall.ps1 -UmbracoMajor Both
```

Each scenario's report records `checks.package` (version, sha256, sourceId, builtUtc) for the install and
`checks.persistence` (sha256, sourceId) for the restart; the run fails when the restart cannot name its
package or names a different one.

## Reading a run's evidence

A run is attributable when its report names, for every installed scenario:

- the same `sourceId` as the working tree the claim is about, and
- the same `sha256` at install and after restart.

Quote both in any acceptance note. A `sourceId` ending in anything but `:clean` means the artifact was packed
from a working tree with uncommitted changes under the package — fine while developing, not evidence for a
release.
