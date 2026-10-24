# UMBFY self-hosted CI

Organisation: [UMBFY](https://github.com/UMBFY).
First repository: [UMBFY.Umbraco.Ecosystem](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem).

This repository holds the initial automation because no separate approved organisation automation repository was available to this session. Extract the reusable workflows later into a dedicated private repository and call them by reviewed commit SHA. Do not create that repository only to move these files.

## What is here

| Area | Location |
| --- | --- |
| Runner install, service, status, update, remove | `scripts/ci/` |
| Disposable Umbraco host and evidence report | `scripts/ci/Start-DisposableUmbracoHost.ps1`, `scripts/ci/Invoke-UiSmoke.ps1`, `scripts/ci/Write-CiReport.ps1` |
| Playwright scenarios | `tests/ci/ui/` |
| Workflows | `.github/workflows/self-hosted-*.yml` and `reusable-self-hosted-*.yml` |
| Rollout | [SELF_HOSTED_ROLLOUT.md](SELF_HOSTED_ROLLOUT.md) |
| Validation results | [VALIDATION.md](VALIDATION.md) |

Existing GitHub-hosted Linux workflows stay as they are. Redis and SQL Server jobs are not moved onto the Windows runner.

## Runner routing

```yaml
runs-on: [self-hosted, Windows, X64, umbfy-ci]
```

When the organisation plan has a restricted group, the same jobs can move to:

```yaml
runs-on:
  group: umbfy-ci-windows
  labels: umbfy-ci
```

One runner executes one job at a time. Add `umbfy-windows-02` later with the same `umbfy-ci` label. Each job uses its own workspace, SQLite file and port.

## Trust limits

- Register the runner at organisation scope, then limit it to `UMBFY.Umbraco.Ecosystem` through runner group `umbfy-ci-windows`.
- The installer refuses to call `config.cmd` until that group lists only this repository.
- Do not run fork pull-request code on this machine. Do not use `pull_request_target` to check out and execute pull-request code.
- A persistent self-hosted runner does not strongly isolate repositories that share it. Keep production deployment runners and credentials on a different machine.
- A new `workflow_dispatch` workflow appears in the GitHub Actions UI only after the file is on the default branch. Do not merge only to expose that button.

## Secrets and configuration names

No secret values belong in the repository. Names used by these scripts:

| Name | Where it lives | Purpose |
| --- | --- | --- |
| `UMBFY_CI_ADMIN_EMAIL` | Process environment, default `ci-admin@umbfy.test` | Synthetic backoffice user |
| `UMBFY_CI_ADMIN_PASSWORD` | Process environment, generated per run | Synthetic backoffice password |
| `UMBFY_CI_SERVICE_PASSWORD` | Process environment during service setup only | Dedicated runner account |
| `UMBFY_CI_DISPOSABLE` | Process environment | Turns on the isolated host overlay and seed |
| `UMBFY_CI_PUBLIC_URL` | Process environment | Public URL of that run |
| `UMBFY_CI_SEED_MANIFEST` | Process environment | Path of the non-secret seed file |
| `UMBFY_CI_EVIDENCE` | Process environment | Evidence directory |
| `UMBFY_CI_UMBRACO_CHANNEL` | Process environment | `17` or `18` |

GitHub Actions secrets are not required for the health, backend, or UI smoke workflows. Do not put production connection strings or customer data in any of these variables.
