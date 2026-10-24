# Docker end-to-end environment

This harness runs the existing Platform Web host in Docker so Environment Manager can be exercised from a host Local site to a Docker Staging site.

## Layout

| Piece | Value |
| --- | --- |
| Dockerfile | `tests/EnvironmentManager/Docker/Dockerfile` |
| Compose | `tests/EnvironmentManager/Docker/compose.yaml` |
| SQL Server compose (not part of the SQLite proof) | `tests/EnvironmentManager/Docker/compose.sqlserver.yaml` |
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
tests/EnvironmentManager/Docker/scripts/harness.sh new-env
tests/EnvironmentManager/Docker/scripts/harness.sh build
tests/EnvironmentManager/Docker/scripts/harness.sh start
tests/EnvironmentManager/Docker/scripts/harness.sh start-local
python3 tests/EnvironmentManager/Docker/scripts/invoke_e2e.py --check-install
python3 tests/EnvironmentManager/Docker/scripts/invoke_e2e.py
tests/EnvironmentManager/Docker/scripts/harness.sh logs
tests/EnvironmentManager/Docker/scripts/harness.sh export
tests/EnvironmentManager/Docker/scripts/harness.sh reset ResetDisposableDockerE2E
```

PowerShell wrappers with the same names live beside `harness.sh`.

## What stays enabled

Remote reads require `X-UMBFY-EM-ApiKey`. HTTP is allowed only for loopback. Private-network targets stay blocked. Live validation stays disabled. The disposable schema control endpoint is enabled only on the host Local process and requires `X-UMBFY-DockerE2E-Key`.

Paid promotion uses a signed Professional test envelope (`env14-test-2026`). The private PEM is not copied into the image.

Evidence is written under `artifacts/environment-manager/docker-e2e/` and is gitignored.
