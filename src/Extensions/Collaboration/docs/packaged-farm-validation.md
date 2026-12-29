# Collaboration V2 — packaged two-process farm gate

The independent release gate uses published v1.0.2 and the exact candidate NuGet artifact on Umbraco 17 and 18. No project-reference fallback is permitted. It records the source commit, both package SHA256 values, phase results and cleanup in per-channel JSON.

## Scenarios

1. Install the previous package into a newly generated SQL Server database. Create and publish native content. Stop the previous process.
2. Boot candidate node A and migrate the database; create a durable discussion and mention notification. Boot candidate node B while A remains running. Both processes must see the original published page, migration tables, discussion and inbox.
3. Write separate presence sessions through the real distributed store and observe them from the other process.
4. Cut both processes' Redis network connections through a loopback TCP proxy. Both must report unreachable Redis and empty presence; each performs native content save/publish and adds a durable discussion reply while Redis remains unavailable.
5. Restore the network without restarting either host. Both must reconnect and observe new cross-node presence sessions. Check the other node's published content and durable reply through the native services, with direct SQL assertions against the disposable database.
6. Stop both candidate processes and clean the generated SQL database and Redis key prefix.

## Run

Use dedicated disposable test services on loopback (SQL Server port 1433 and Redis port 6379), never a customer instance. Set `COLLABORATION_FARM_SQLSERVER_CONNECTION` via the environment to a master connection with permission to create/drop temporary test databases. Python 3 and PowerShell 7.2+ are required.

```powershell
pwsh ./scripts/Pack-Extension.ps1 -Name Collaboration
pwsh ./scripts/Validate-Collaboration-PackagedFarm.ps1 -NupkgPath ./artifacts/packages/Collaboration/UMBFY.Umbraco.Collaboration.2.0.0-preview.2.nupkg
```

Use the actual candidate filename if different. The `Collaboration Packaged Farm` workflow runs isolated U17/U18 jobs with SQL Server and Redis containers, uploading evidence from `artifacts/collaboration-packaged-farm/evidence/`. Both must pass for the applicable candidate and commit; a successful source-host test does not replace these results.

## Scope and remaining release checks

Two full Umbraco TestServer hosts run in separate OS processes with distinct content roots and shared SQL Server, Data Protection keys and Redis namespace. This is a controlled sequential upgrade followed by concurrent operation, not a proof of concurrent rolling upgrades, externally routed browser authentication, load-balancer behavior, Examine indexing, or SignalR client reconnection (covered separately by the Redis integration suite). It does not certify production release until CI and the remaining load and human acceptance gates pass. No package publishing, production configuration or runtime code is changed.
