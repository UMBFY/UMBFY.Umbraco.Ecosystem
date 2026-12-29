# Human release checklist — Collaboration V2

**Owner only.** This checklist does not approve a stable version, merge, tag, publish or deploy anything. Current version: `2.0.0-preview.2`; proposed stable version: `2.0.0`.

## Candidate preparation

- [ ] Owner approves version and [release notes](RELEASE-NOTES-v2.0.0.md); update preview status, changelog, csproj version/assembly/file versions as appropriate, Client package.json, package manifest and root npm lock workspace version consistently.
- [ ] Confirm the supported Umbraco range and actual nuspec dependency ranges for Shared and Hub; verify compatible versions are available on NuGet before publishing Collaboration. Do not publish dependencies automatically.
- [ ] Check package metadata, MIT/free classification, compiled client assets, readme, icon and exclusion of build tooling.
- [ ] Approve screenshot selection and public documentation destination; serve and verify package-specific Marketplace JSON at the package project URL before Marketplace sync. The repository's Marketplace architecture policy permits only `https://www.umbfy.com` URL values (apart from the schema URL). Keep the listing's Screenshots empty until the owner approves first-party screenshot hosting and a compatible URL policy. Do not deploy from this PR.

Selected real V2 preview screenshots remain in the [browser evidence index](screenshots/v2/README.md) and are available for owner review:

- [native assignee picker](https://raw.githubusercontent.com/UMBFY/UMBFY.Umbraco.Ecosystem/b58d47fb23e312a1886eb10e13daa9a7d2d6aaac/src/Extensions/Collaboration/docs/screenshots/v2/umbraco-18-team-workspace-assignee.png)
- [editorial task board](https://raw.githubusercontent.com/UMBFY/UMBFY.Umbraco.Ecosystem/b58d47fb23e312a1886eb10e13daa9a7d2d6aaac/src/Extensions/Collaboration/docs/screenshots/v2/umbraco-18-task-board.png)
- [block change request](https://raw.githubusercontent.com/UMBFY/UMBFY.Umbraco.Ecosystem/b58d47fb23e312a1886eb10e13daa9a7d2d6aaac/src/Extensions/Collaboration/docs/screenshots/v2/pr570-umbraco-18-block-change-request-sidebar.png)
- [personal notification preferences](https://raw.githubusercontent.com/UMBFY/UMBFY.Umbraco.Ecosystem/b58d47fb23e312a1886eb10e13daa9a7d2d6aaac/src/Extensions/Collaboration/docs/screenshots/v2/pr573-umbraco-18-notification-preferences-sidebar.png)

## Exact candidate evidence

- [ ] Record approved source SHA, nupkg and snupkg hashes, dependency versions, CI run URLs and artifacts in [RELEASE-ARTIFACT.md](RELEASE-ARTIFACT.md).
- [ ] Run source verification for both channels, frontend checks, ecosystem architecture and distribution/package content, security and reproducibility gates without skipped required checks.
- [ ] Validate clean packaged install and 1.0.2 upgrade/restart on U17/U18 × SQLite/SQL Server.
- [ ] Validate packaged two-node Redis/SQL Server farm on U17 and U18, including outage/recovery and native save/publish.
- [ ] Validate four durable load jobs and both presence soak jobs; inspect measured timings and evidence (not a production SLA).
- [ ] Validate U17/U18 authorized browser journeys, including variant permissions and privacy; inspect screenshots and record final candidate evidence.
- [ ] Rehearse backup/restore and upgrade in a representative staging deployment; accept operational limitations and retention policies.

## Publish gate

- [ ] Owner reviews and merges the approved candidate to develop, promotes to main according to [repository release policy](../../../../docs/publishing/RELEASING.md), and confirms exact release commit evidence (rerun manually if path filters skip a required gate).
- [ ] Confirm NuGet Trusted Publishing configuration and artifact identity; no substitution of an unvalidated build.
- [ ] **Explicit owner approval to publish**. Only then may the owner create the matching package tag (e.g. `Collaboration/v2.0.0` if approved). Verify successful publication and Marketplace sync separately.

Historical COL-14/V1 acceptance and frozen artifact records do not certify V2. Never mark skipped gates as passed for this release.
