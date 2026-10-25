# Validation results

Local evidence stays under `artifacts/ci/`, which is gitignored. These results are from this Windows machine. They are not a GitHub Actions run.

The UI binaries were built from the working tree on `feature/self-hosted-ci-testing` while `HEAD` was `85fe43ab1228ca17c3840f46236ba91546df6ded`. Package informational versions in the seed manifest stamp that commit. The report writer fix after that run does not change the tested application.

## EXECUTED AND PASSED

- Runner prerequisites on `MADNATX` (Windows 11 x64, PowerShell 7, git 2.55, .NET SDK 10.0.402, Node 24.19.0, npm 11.17.0). nuget.org and npmjs returned HTTP 200. No credentials were sent.
- Backend validation `artifacts/ci/local-backend-20261024`: Domain tests 65 passed, 0 failed. Architecture tests 32 passed, 0 failed. No UI screenshots were produced.
- UI smoke `artifacts/ci/local-ui-20261024j`, Umbraco 18.1.1, channel 18, Chromium headless. Five scenarios passed, zero failed:
  - Frontend home and navigation at desktop 1440x900, tablet 834x1112, and mobile 390x844.
  - Backoffice login and the installed Content Guard dashboard (`UMBFY Content Guard`, `Content Health`).
  - Article summary saved, reloaded, published, and visible on the frontend as `Synthetic article for CI. Updated by CI.`
- Each executed UI scenario captured an initial screenshot and a result screenshot. The publish scenario also captured the saved and reloaded states. Inspected screenshots show the synthetic pages and the Content Guard dashboard. The login screenshot shows an empty password field.
- Host logs in that run do not contain the generated password prefix.
- The disposable workspace `artifacts/ci-workspaces/local-ui-20261024j-A` was deleted after the run. Evidence under `artifacts/ci/local-ui-20261024j` remains.
- `scripts/ci/Write-CiReport.ps1` was run against that evidence after a StrictMode fix and wrote `summary/report.md` and `summary/report.html` with links to the screenshots.
- `Install-OrganisationRunner.ps1 -VerifyDownloadOnly` downloaded official `actions-runner-win-x64-2.338.1.zip`, verified its published checksum, and deleted the archive.
- Existing runner `umbfy-win-ci-01` was moved from the organisation Default group into `umbfy-ci-windows` and then connected with `Start-ActionsRunner.ps1`. GitHub reported it online and idle. See the Runner section.

## FAILED

No current validation failure remains in the executed path. Earlier boots failed while native SQLite, Publish Guard, the Clean starter root, and the textbox editor alias were being corrected. Those runs did not produce a passing UI result.

During the passing smoke, the report step threw `The property 'error' cannot be found` before the StrictMode fix. The Playwright process itself exited 0. The report now exists for that same evidence.

## BLOCKED

- `starter-kit`: site-builder scenarios are on `feature/starter-kit`, not this branch.
- `environment-manager-transfer`: role A/B can start two hosts. No transfer was executed and destination state was not verified.
- `hub`: the package is in the host. No Hub dashboard scenario was executed.
- `licensing`: needs protected test configuration.
- `customer-portal`: separate host, not started here.
- `clean-nuget-install`: this host is project references. It does not prove a clean NuGet install.
- `visual-baseline`: no approved baselines. The baseline workflow does not accept new images.
- Publish Guard policy: the disposable overlay turns it off so a fresh index does not cancel the seed. This run does not prove that policy.
- Windows service account `UMBFY-CiRunner`: documented in `scripts/ci/Install-RunnerService.ps1`. Not created. Setup needs an elevated session and `UMBFY_CI_SERVICE_PASSWORD`.
- GitHub Actions execution of the new workflows. They are not on the default branch `main`, and the self-hosted runner is not registered. A local pass is not a GitHub pass. Do not merge only to expose `workflow_dispatch`.

## NOT RUN

- Umbraco 17. The scripts accept `-Channel 17`. No channel 17 host was started.
- `Invoke-CleanPackageInstall.ps1 -Execute`.
- A new registration named `umbfy-windows-01`. The existing `umbfy-win-ci-01` was kept.
- Windows service installation. Interactive start did run.
- Push and schedule triggers. They stay commented out until a self-hosted GitHub run passes.
- Redis and SQL Server suites on this Windows profile.
- Linux and Docker.

## Runner

`C:\UMBFY\ActionsRunner` already contained runner `umbfy-win-ci-01` (labels `self-hosted`, `Windows`, `X64`, `umbfy-ci`, version 2.338.1). `Install-OrganisationRunner.ps1` refused to register a second runner there. The requested name `umbfy-windows-01` was not created.

That runner was in the organisation Default group, whose visibility is all repositories. It was moved into `umbfy-ci-windows`. That group still lists only `UMBFY/UMBFY.Umbraco.Ecosystem`. It is not in the Default group.

`Start-ActionsRunner.ps1` connected it. GitHub reported the runner online and idle. It is the interactive process for the current user, not Windows service `UMBFY-CiRunner`. It stops when that process stops. Service installation still needs an elevated session and `UMBFY_CI_SERVICE_PASSWORD`.
