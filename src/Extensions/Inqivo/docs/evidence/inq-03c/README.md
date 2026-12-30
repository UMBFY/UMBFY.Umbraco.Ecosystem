# INQ-03C — Real browser evidence

Captured from the disposable Umbraco project-reference host on pull request [#624](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/pull/624), not a mock-up or a production/customer database. Source head: `ee4f8de64eb5fefb608b8af8973c33ce009922be`; checked-out PR merge commit: `47e69940ba56572a8fb4bc9549df82880817e0c6`. Both browser jobs passed all six scenarios, zero failed, skipped or flaky. This commit only preserves the original PNGs and evidence documentation; no runtime or test change.

## Validation results

- [Browser validation](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/actions/runs/52590733767) — [Umbraco 17](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/actions/runs/52590733767/job/162731253146), [Umbraco 18](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/actions/runs/52590733767/job/162731253785); Chromium, 6/6 each.
- [Foundation](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/actions/runs/52590734074) — success, both channels.
- [Migrations](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/actions/runs/52590733773) — success, Umbraco 17 and 18 × SQLite and SQL Server.
- [General CI](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/actions/runs/52590733764) — success.

The initial browser run encountered a Playwright native-disabled assertion incompatibility with the custom UUI host. The corrected run asserts the UUI disabled property and attribute and that clicking a disabled archive control does not open a confirmation. Both channels passed without relaxing archive protection.

## Screenshots

Both channels use the standard available backoffice content width at 1440×900. The history panel also stacks at 1000×900. Snapshot and current-draft labels are intentionally different, and the unsaved edit survives selecting an older publication.

| Screen | Umbraco 17 | Umbraco 18 |
| --- | --- | --- |
| Empty history | [PNG](u17-versions-empty.png) | [PNG](u18-versions-empty.png) |
| Current published version | [PNG](u17-versions-current.png) | [PNG](u18-versions-current.png) |
| Older immutable snapshot | [PNG](u17-version-snapshot.png) | [PNG](u18-version-snapshot.png) |
| Stacked history (1000×900) | [PNG](u17-versions-stacked.png) | [PNG](u18-versions-stacked.png) |
| Archive confirmation | [PNG](u17-archive-confirm.png) | [PNG](u18-archive-confirm.png) |
| Archived form retaining history | [PNG](u17-archived-history.png) | [PNG](u18-archived-history.png) |
| Full-width builder and single-choice icon | [PNG](u17-form-studio-builder.png) | [PNG](u18-form-studio-builder.png) |

These are unmodified viewport captures (not stitched or cropped). Contents below the visible viewport remain scrollable. This verifies the tested viewport sizes, not a complete mobile or accessibility certification.

## Provenance

Artifacts from the successful browser run ([run artifacts](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/actions/runs/52590733767)). ZIP SHA-256 digests were verified before extraction.

- `inqivo-browser-umbraco-17` (artifact 18173114282): `sha256:c1df87276e1c0e579e8d39c90b0b10e4999a73c9dbbbfe520bab9d64054277ee`
- `inqivo-browser-umbraco-18` (artifact 18172948996): `sha256:22cf9a2c5c7927ba96ec11892ebb5a39b62f5a910036eaab95430613e2f9bb49`

Each committed PNG's SHA-256 matches the extracted original, and the Git blob SHA was verified before committing.

| File | SHA-256 |
| --- | --- |
| [u17-versions-empty.png](u17-versions-empty.png) | `bb3241a454cfd378236b484935f28a97ca914076f160a0f71997c9a0e60d01e4` |
| [u17-versions-current.png](u17-versions-current.png) | `7eabe5eabfcbb15d17b774d115829d0171021ecf01ad29a81574a2a1e0509061` |
| [u17-version-snapshot.png](u17-version-snapshot.png) | `bfea6515e0b0a579f8ce6f5c49ec8cf27128aa2e3d5de8f17795a590fb055065` |
| [u17-versions-stacked.png](u17-versions-stacked.png) | `74daadd646bdbdf0635e819904e5b1cea6f02d04003451549f7b2516535ccc01` |
| [u17-archive-confirm.png](u17-archive-confirm.png) | `5caf88268d39678324c1bf0ed25dd35012bec61b87543d2a6a0883d1bcd4fcb3` |
| [u17-archived-history.png](u17-archived-history.png) | `a7d272507c4f1a147dda397b6faa89a143922502fc724db0565e80798e3484c8` |
| [u17-form-studio-builder.png](u17-form-studio-builder.png) | `66d48332aeb35caf2c174ca9d57e023e38018357725ccd8575440a8f4148933c` |
| [u18-versions-empty.png](u18-versions-empty.png) | `0b40cc3c17f838e533fd6b63cb1a3ece2b482a6b4668f06568ff96da553e6cc5` |
| [u18-versions-current.png](u18-versions-current.png) | `318ae711259cb05f134b52497e27c158ee325d926a6b33979d9f63d0f7ed7097` |
| [u18-version-snapshot.png](u18-version-snapshot.png) | `ebc51457d24fe366602981ead451fac8e3a94b61df5bb2cfa277d49966e7d301` |
| [u18-versions-stacked.png](u18-versions-stacked.png) | `8aa34ba14d0e2bbd3108496f5072294119fa52857b12aaeedcceae8ffde795d9` |
| [u18-archive-confirm.png](u18-archive-confirm.png) | `1e48889e5c89f026d55660d1482300c53fb44b6e0e55c938f1dba2dbc487f56e` |
| [u18-archived-history.png](u18-archived-history.png) | `91e8fbc0e1b587d4718ed3097e8dc6c2be03f8d7d81973ba2b8ee7007af1972d` |
| [u18-form-studio-builder.png](u18-form-studio-builder.png) | `f8af3eb82ffd4f4a676794e0e84d294ff265ff1ef6809990ac7f8266ea7ec960` |

## Boundaries

This milestone reads the approved backoffice history and archive API; it does not create a public renderer or store submissions. The historical preview is inert. Archiving a clean saved draft is irreversible in V1 and retains every published snapshot; restore, delete and duplication are not introduced. This is not clean NuGet installation or release certification. INQ-04 and INQ-09 remain separate milestones.
