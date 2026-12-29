# Release artifact

## V2 candidate — pending owner acceptance

Current version: `2.0.0-preview.2`; proposed stable version: `2.0.0`. No stable V2 artifact, SHA256 or final source SHA is approved yet. Record candidate nupkg/snupkg filenames, hashes, source SHA, resolved dependencies and exact candidate CI evidence here after version approval. Verify reproducibility separately; do not substitute artifacts built from different source/version.

### Successful development validation (not final candidate certification)

| Gate | Tested PR head | CI evidence |
| --- | --- | --- |
| Packed U17/U18 farm | `8084673b92c6421140a95af8bcebdab77402a744` | [#596](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/actions/runs/52443001577) |
| Four durable load and two presence soak jobs | `35f3e4594a6aa9c7dd5c1ea18a3725b49c892322` | [#597](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/actions/runs/52443956555) |
| Distribution and packaged SQL Server upgrade | `b25ac7fee280ef7e8e50c8969502d1e8621178f3` | [#599](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/actions/runs/52447200052) |
| Authorized browser security (U17/U18) | `6d30d4ac0d52b737091a004f3bd2128246553cad` | [#601](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/actions/runs/52447067590) |

All four PRs are merged. Evidence relates to the tested development revisions; rerun required gates on the approved final candidate. See [owner checklist](HUMAN-RELEASE-CHECKLIST.md).

## Historical V1 records (frozen, not V2 release instructions)

Historical artifact for Collaboration **1.0.1**.

| Field | Value |
| --- | --- |
| Package version | `1.0.1` |
| Filename | `UMBFY.Umbraco.Collaboration.1.0.1.nupkg` |
| Path | `artifacts/packages/Collaboration/UMBFY.Umbraco.Collaboration.1.0.1.nupkg` |
| SHA256 | `0e0089a6f5a1b7779c113156b538b01bab345b13ff5d49545fe545f16011876a` |
| Source commit SHA | `4f0de8c961aae80297cdcc5aa7a4290b4a798d9b` |
| Dependency | `UMBFY.Umbraco.Shared` `[1.0.0,2.0.0)` (Hub **not** included) |
| Proposed for release | Yes (pending human publish approval) |

## Prior stable (frozen)

| Field | Value |
| --- | --- |
| Package version | `1.0.0` |
| Filename | `UMBFY.Umbraco.Collaboration.1.0.0.nupkg` |
| Path | `artifacts/packages/Collaboration/UMBFY.Umbraco.Collaboration.1.0.0.nupkg` |
| SHA256 | `0803aff94162dbb6b58feb54752efa7cab09934f7956e7086648a890ccbc719c` |
| Source commit SHA | `ad7bd882a108a2caddc5887fd0f771d915246488` |

## Prior RC (frozen)

| Field | Value |
| --- | --- |
| Package version | `1.0.0-rc.1` |
| Filename | `UMBFY.Umbraco.Collaboration.1.0.0-rc.1.nupkg` |
| Path | `artifacts/packages/Collaboration/rc/UMBFY.Umbraco.Collaboration.1.0.0-rc.1.nupkg` |
| SHA256 | `2f964c36ab333c6cbfe1ca9646302dabb2360bb859103bda23cfeed2ce495252` |
| Source commit SHA | `cb85ac7ed989fff8105dfa5628d324a12be711de` |

These V1 records are retained for historical traceability only.
