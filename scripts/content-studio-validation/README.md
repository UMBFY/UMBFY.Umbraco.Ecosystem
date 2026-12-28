# Content Studio validation helpers (M3.7B)

Disposable environment helpers for local / cloud-agent runtime validation. **Never commit secrets.**

## Scripts

| Script | Purpose |
| --- | --- |
| `Start-ContentStudioPilotHost.sh` / `.ps1` | Disposable Umbraco **18** HTTPS pilot host (SQLite + durable DP keys + OpenAI on Web only). `--fake-ai` / `-FakeAi` / `CONTENT_STUDIO_PILOT_FAKE_AI=1` registers Web-only `PilotFakeAiProvider`. See [REAL-WEBSITE-PILOT.md](../../docs/packages/ContentStudio/REAL-WEBSITE-PILOT.md) |
| `Run-ContentStudio-E2E.mjs` | Unpaid Playwright + Management API E2E (login → fake connection → consent → Optimize SEO → apply → revert). Evidence: [VALIDATION-EVIDENCE-E2E.md](../../docs/packages/ContentStudio/VALIDATION-EVIDENCE-E2E.md) |
| `Start-ContentStudioSqlServer.ps1` / `.sh` | Start or reuse disposable SQL on port **14333** |
| `Run-ContentStudio-MultiNode.ps1` | Two-node shared SQL + DP keys harness / documentation |
| `../Run-ContentStudio-Validation.ps1` | Full orchestrator (pack → tests → SQL → host → Playwright) |
| `../Run-ContentStudio-Validation.sh` | Bash mirror of automated suites (no `pwsh` required) |

## Docker

- Compose file: [`docker-compose.content-studio-validation.yml`](../../docker-compose.content-studio-validation.yml)
- Default container: `umbfy-cs-validation-sql`
- `-ReuseEnvironment` / `--reuse` also accepts already-running `umbfy-cs-m37b-sql`
- Prefer `docker`; if the user is not in the docker group, helpers use `sudo docker` and say so

```bash
export MSSQL_SA_PASSWORD='…'   # never commit
source scripts/content-studio-validation/Start-ContentStudioSqlServer.sh --reuse
# exports CONTENT_STUDIO_SQLSERVER_CONNECTION
```

```powershell
$env:MSSQL_SA_PASSWORD = '…'
./scripts/content-studio-validation/Start-ContentStudioSqlServer.ps1 -ReuseEnvironment
```

## Environment variables (values never committed)

| Variable | Role |
| --- | --- |
| `MSSQL_SA_PASSWORD` / `CONTENT_STUDIO_SQL_SA_PASSWORD` | SA password for compose / start script |
| `CONTENT_STUDIO_SQLSERVER_CONNECTION` | ADO.NET connection for schema tests |
| `CONTENT_STUDIO_SQLSERVER_CONNECTION_TEMPLATE` | Optional template with `{PASSWORD}` |
| `CONTENT_STUDIO_DP_KEYS_PATH` | Shared Data Protection key-ring folder (multi-node) |
| `CONTENT_STUDIO_VALIDATION_FEED` | Temp NuGet feed path for clean-install packs |
| `UMBFY_CI_ADMIN_EMAIL` / `UMBFY_CI_ADMIN_PASSWORD` | Backoffice admin for Playwright |
| `UMBFY_CI_EDITOR_EMAIL` / `UMBFY_CI_EDITOR_PASSWORD` | Optional editor account |
| `UMBFY_CI_BASE_URL` / `UMBFY_CI_EVIDENCE` | Playwright host + evidence root |
| `OPENAI_API_KEY` + `CONTENT_STUDIO_OPENAI_BUDGET_USD` | Real OpenAI **opt-in only** |

See [M3-7-LOCAL-VALIDATION.md](../../docs/packages/ContentStudio/M3-7-LOCAL-VALIDATION.md) and
[DATA-PROTECTION-RUNBOOK.md](../../docs/packages/ContentStudio/DATA-PROTECTION-RUNBOOK.md).
