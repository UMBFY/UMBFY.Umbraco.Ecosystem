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

## Runner routing (since 24 December 2026)

The repository is public, so GitHub's standard hosted runners carry no minutes bill. Every CI, QA, packaging and
validation job runs on a GitHub-hosted runner:

| Runner | Jobs |
| --- | --- |
| `ubuntu-latest` | `ci` (with a Redis service: packing Collaboration runs its Redis suites), `starter-kit-cms-validation`, `qa / starter-kit-qa`, `ci-redis`, `ecosystem`, `ecosystem-sqlserver`, the release and Collaboration jobs |
| `windows-latest` | `site-transfer-live-validation`, the Site Transfer release candidate, `package.yml`, and the manual backend / UI smoke / regression / visual baseline workflows |

Linux is the default for new jobs. On the first hosted run (24 December 2026), `windows-latest` could not run
`ci` at all (no Docker services, so no Redis) and ran `starter-kit-cms-validation` for over 25 minutes. On
Linux, the same `ci` steps took about 7 minutes and the CMS validation about 4.5. Starter Kit QA fails its setup
step on both platforms for a product reason, not a runner one: see the Starter Kit RELEASE-GATES section 26. `scripts/ci` runs on both: `npm`/`npx`, the runtime identifier, the SQLite
native library, the process table and the clean-up path are chosen per platform in `Ci.Common.ps1`. Hosted runners are a fresh image per job,
so a fork's pull request runs too, with a read-only token and no secrets; the `head.repo` gate below no longer
applies to those jobs.

Three workflows stay on the self-hosted machine, all started by hand:

| Workflow | Why it stays |
| --- | --- |
| `deploy-ecosystem.yml` | Deploys the platform with that machine's Web Deploy (`msdeploy.exe`) and the `ECO_Test` environment's credentials. An owner action. |
| `self-hosted-runner-health.yml` (`reusable-self-hosted-health.yml`) | Diagnoses the self-hosted runner itself. |
| `self-hosted-windows-foundation.yml` | Same, for the runner's first set-up. |

`Test-RunnerPrerequisites.ps1` keeps its 20 GiB free-space floor on the self-hosted machine and only warns on a
hosted runner (`RUNNER_ENVIRONMENT=github-hosted`), which starts empty for every job.

The rest of this page describes the self-hosted runner, which still serves those three workflows.

## What a pull request runs (since 28 December 2026)

`CI` (`.github/workflows/ci.yml`) starts with an `impact` job. It runs `scripts/ci/impact.sh` over the pull request's
changed files, and the other jobs run only for the areas the change can affect.

| Changed | Runs |
| --- | --- |
| `src/Extensions/<Package>/**`, `docs/packages/<Package>/**`, `tests/<Package>/**` | That package: its client (lint, type check, tests, build), its test projects, pack and validate, and its specialised jobs |
| `tests/qa/**` | Starter Kit |
| `tests/ci/ui/specs/collaboration-*`, `scripts/Validate-<Package>-*` | That package |
| `src/Ecosystem/**`, `tests/UMBFY.Ecosystem.*` | Platform tests and `ecosystem-sqlserver` (the capability catalogue also runs Starter Kit, Site Transfer and Content Studio) |
| Hub | Hub, plus the platform tests (the Hub ↔ platform contract) |
| `docs/**` (outside `docs/packages`), Markdown, `.claude/**`, other workflows | Only the architecture tests |
| `src/Shared/**`, `src/Platform/**`, `deploy/**`, `build/**`, `scripts/**` (other), `Directory.*`, `global.json`, root npm files, the solution, `ci.yml`, **any path not listed** | Everything |

The architecture tests always run. A **push to `develop`** and a manual run always run everything, so a merge is
checked in full even when its pull request was not. The rules fail safe: an unknown path runs everything.

To add a rule, change `scripts/ci/impact.sh` and add a case to `scripts/ci/impact.test.sh`; the `impact` job runs
the self-test first. To see what a branch would run: `scripts/ci/impact.sh --base origin/develop`. Separate
workflows (`Starter Kit QA`, Collaboration browser validation, Site Transfer release candidate) keep their own
`paths:` filters.

## Self-hosted runner routing (MADNATX)

Organisation customer self-hosted runner labels:

```yaml
runs-on: [self-hosted, Windows, umbfy-ci]
```

Primary CI (`ci.yml` build/test, Starter Kit CMS validation, Site Transfer live validation, package pack, Site Transfer RC, collaboration frontend) targets those labels. Jobs that need GitHub Actions `services:` Docker containers (Redis, SQL Server) stay on `ubuntu-latest` — Windows runners cannot host those service containers. Redis COL-08 suites run as `ci-redis`; SQL Server persistence stays as `ecosystem-sqlserver`.

Before `actions/setup-dotnet` on Windows self-hosted jobs, set:

```yaml
env:
  DOTNET_INSTALL_DIR: ${{ runner.temp }}\dotnet
  DOTNET_ROOT: ${{ runner.temp }}\dotnet
```

MADNATX cannot write to Program Files; the SDK installs under runner temp.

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
- Do not run fork pull-request code on this machine. Self-hosted jobs require `github.repository == 'UMBFY/UMBFY.Umbraco.Ecosystem'` and, on `pull_request`, `head.repo.full_name == github.repository`. Do not use `pull_request_target` to check out and execute pull-request code.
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
