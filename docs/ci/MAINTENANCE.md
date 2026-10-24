# Runner maintenance

- Re-run `scripts/ci/Test-RunnerPrerequisites.ps1` after SDK, Node or runner updates.
- Update bits with `scripts/ci/Update-ActionsRunner.ps1`. It verifies the official checksum and only restarts a service whose name contains `umbfy-windows-01`.
- Remove the runner from the GitHub UI or with `scripts/ci/Remove-ActionsRunner.ps1 -Apply`. The script deletes only `C:\UMBFY\ActionsRunner` after `config.cmd remove` succeeds.
- Delete old `artifacts/ci-workspaces` directories after confirming their processes have stopped. Do not delete `artifacts/ci` evidence until the report has been downloaded.
- Watch free disk weekly. Builds refuse to start below 20 GiB free on the repository drive or `C:`.
- Keep the service account password out of scripts and logs. Rotate it by setting a new `UMBFY_CI_SERVICE_PASSWORD` and reinstalling the service from an elevated session.
- Reinstall Playwright browsers as `UMBFY-CiRunner` after a Playwright upgrade.
- Do not change the machine NuGet configuration for a run. Publish uses the repository `NuGet.config`.
- Do not store a personal `gh` login in the service account profile.
