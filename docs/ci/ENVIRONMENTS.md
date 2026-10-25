# Disposable Umbraco environments

`scripts/ci/Start-DisposableUmbracoHost.ps1` publishes `UMBFY.Umbraco.Web` for channel 17 (`17.6.2`) or 18 (`18.1.1`) into a unique workspace under `artifacts/ci-workspaces/`. Each run gets its own SQLite file, content root, media folder and loopback port. Docker is not required.

The host kind is `validation-host-project-reference`. The published application contains the extension projects from this commit. It does **not** prove that those projects' NuGet packages install into a clean Umbraco site. `scripts/ci/Invoke-CleanPackageInstall.ps1 -Execute` packs Shared, Hub and one extension and runs the existing package validator. That is still a package check, not a fresh website install, unless a package-specific clean-install script is run on purpose.

## Seeding

The validation host references the Clean starter kit. Its installed root uses a view that needs generated models. The disposable seed unpublishes every other published root so `UMBFY CI Home` is the page at `/`.

Seeding runs after the host has left the startup lock. Content Guard's first index rebuild and the seed both need a SQLite write lock, and doing both inside `UmbracoApplicationStarted` can stall boot.

When `UMBFY_CI_DISPOSABLE=true`, startup creates and publishes:

- Home: `UMBFY CI Home` at `/`
- Child: `CI Article` at `/ci-article/`

The administrator is `ci-admin@umbfy.test`. The password is generated in memory for that process. It is not committed and it is stripped from logs when the smoke script finishes. The seed manifest records package ids and versions and contains no credentials.

Channel JSON is applied before this overlay, so the overlay sets the public URL, unattended install flags and SQLite connection only for disposable runs. It also sets `UMBFY:ContentGuard:PublishGuard:Enabled` to false. A fresh SQLite database has no trusted dependency index, and Publish Guard fail-closes that state, which cancels the seed publish. The Content Guard dashboard scenario still runs. This host does not prove Publish Guard policy. Normal `Run-ValidationHost.ps1` behaviour is unchanged.

## Two environments

Start the script twice with `-Role A` and `-Role B`. They do not share the workspace, database or port. Environment Manager transfer assertions are not executed. Preparing two processes is not a transfer test.

## Cleanup

`Stop-DisposableUmbracoHost.ps1` stops only the recorded process tree whose command line contains that run's publish directory, deletes the credential file, and deletes the workspace only when it is under `artifacts/ci-workspaces/`. Evidence under `artifacts/ci/` is kept. Evidence retention is separate from workspace cleanup.

## Linux and Docker

Not part of this Windows path. A later runner can publish the same host on Linux, keep SQLite or add the existing SQL Server workflow, and reuse the Playwright project with a Linux browser install. Do not make Docker a requirement for the Windows smoke path.
