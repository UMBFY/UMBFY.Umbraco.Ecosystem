# Docker end-to-end environment

This harness runs the existing Platform Web host in Docker so Site Transfer can be exercised from a host Local site to a Docker Staging site.

## Layout

| Piece | Value |
| --- | --- |
| Dockerfile | `tests/SiteTransfer/Docker/Dockerfile` |
| Compose | `tests/SiteTransfer/Docker/compose.yaml` |
| SQL Server compose (not part of the SQLite proof) | `tests/SiteTransfer/Docker/compose.sqlserver.yaml` |
| Image | `umbfy-platform-web:17.6.2` |
| Staging URL | `http://127.0.0.1:8085` |
| Host Local URL | `http://127.0.0.1:44373` |
| Staging identity | `ENV-DOCKER-STAGING` |
| Local identity | `ENV-LOCAL` |
| Database | Fresh SQLite at `/data/db/Umbraco.sqlite.db` |
| Channel | Umbraco 17.6.2 |

Windows `https://localhost:44372` remains the channel file default. Docker and the host Local process override `Umbraco:CMS:WebRouting:UmbracoApplicationUrl` with environment variables after the channel JSON is loaded.

## Commands

```bash
tests/SiteTransfer/Docker/scripts/harness.sh new-env
tests/SiteTransfer/Docker/scripts/harness.sh build
tests/SiteTransfer/Docker/scripts/harness.sh start
tests/SiteTransfer/Docker/scripts/harness.sh start-local
python3 tests/SiteTransfer/Docker/scripts/invoke_e2e.py --check-install
python3 tests/SiteTransfer/Docker/scripts/invoke_e2e.py
tests/SiteTransfer/Docker/scripts/harness.sh logs
tests/SiteTransfer/Docker/scripts/harness.sh export
tests/SiteTransfer/Docker/scripts/harness.sh reset ResetDisposableDockerE2E
```

PowerShell wrappers with the same names live beside `harness.sh`.

## What stays enabled

Remote reads require `X-UMBFY-EM-ApiKey`. HTTP is allowed only for loopback. Private-network targets stay blocked. Live validation stays disabled. The disposable schema control endpoint is enabled only on the host Local process and requires `X-UMBFY-DockerE2E-Key`.

Paid promotion uses a signed Professional test envelope (`env14-test-2026`). The private PEM is not copied into the image.

Evidence is written under `artifacts/site-transfer/docker-e2e/` and is gitignored.
