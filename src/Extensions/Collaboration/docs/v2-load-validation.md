# V2 load validation (release gate)

The Collaboration V2 Load workflow runs a real Umbraco source host with the package migrations and production durable stores for each U17/U18 × SQLite/SQL Server combination. It also runs the existing COL-12 extended presence/Redis suite on both channels. No production data or external site is used.

| Workload | Normal host smoke | Dedicated release job |
| --- | ---: | ---: |
| Discussion/task rows on a real content resource | 120 | 600 |
| Reply, inbox, activity records | 120 each | 600 each |
| Concurrent independent read workers | 4 | 8 |
| Rounds per reader | 4 | 12 |
| Native save and publish operations | 3 each | 8 each |

The durable workload verifies exact pagination identities and recipient isolation, concurrent list queries, replies, native save/publish with the loaded database, bounded notification retention (old unread and recent read survive), bounded activity cleanup, and native resource deletion cleanup. The test verifies the requested database provider and fails on incorrect data or a severe latency regression (per measured operation 15 seconds; native operations 30 seconds). These conservative smoke ceilings are **not** a production SLA.

JSON evidence includes provider, profile, counts, pass/fail, per-operation sample counts, p50, p95 and maximum wall-clock latency in milliseconds. TRX includes test results. Compare like-for-like environments and workloads; the host excludes search indexing as in existing host tests. Presence soak evidence is TRX; this does not establish a Redis memory ceiling or browser/HTTP throughput SLA.

## Local execution

```bash
dotnet test src/Extensions/Collaboration/tests/UMBFY.Umbraco.Collaboration.HostTests -c Release -p:UmbracoChannel=18 --filter FullyQualifiedName~CollaborationV2LoadTests
```

Set `COLLABORATION_V2_LOAD_EXTENDED=1` for release volume, `COLLABORATION_V2_LOAD_EXPECT_PROVIDER` to sqlite or sqlserver and `COLLABORATION_V2_LOAD_EVIDENCE` to a disposable JSON path. For SQL Server, supply the existing `COLLABORATION_SQLSERVER_CONNECTION` environment variable for a dedicated disposable local instance (master connection with permission to create/drop test databases). Repeat with channel 17. Dispatch the CI workflow against the exact candidate commit for release.

This is source-host storage and operation validation, not a substitute for the packaged farm, authorized browser journeys or user-level performance benchmarks. All four durable load and both presence soak jobs passed in [PR #597](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/actions/runs/52443956555). Inspect the run artifacts for measured timings; rerun at the exact approved candidate. No release or production SLA is certified by this document alone.
