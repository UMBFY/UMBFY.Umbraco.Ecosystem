# Windows organisation runner

Default installation:

| Setting | Value |
| --- | --- |
| Directory | `C:\UMBFY\ActionsRunner` |
| Name | `umbfy-windows-01` |
| Label | `umbfy-ci` |
| Group | `umbfy-ci-windows` |
| Service account | `UMBFY-CiRunner` |

Scripts, from PowerShell 7 in this repository:

| Script | Purpose |
| --- | --- |
| `scripts/ci/Test-RunnerPrerequisites.ps1` | OS, tools, SDK roll-forward, disk, nuget.org and npmjs |
| `scripts/ci/Install-OrganisationRunner.ps1` | Download, checksum, restricted registration |
| `scripts/ci/Start-ActionsRunner.ps1` | Foreground `run.cmd` |
| `scripts/ci/Install-RunnerService.ps1` | Windows service under the dedicated account |
| `scripts/ci/Get-RunnerStatus.ps1` | Local service and, when permitted, GitHub status |
| `scripts/ci/Invoke-RunnerTroubleshooting.ps1` | Queued or offline diagnosis |
| `scripts/ci/Update-ActionsRunner.ps1` | Replace bits after a checksum check |
| `scripts/ci/Remove-ActionsRunner.ps1` | Remove token, then delete only `C:\UMBFY\ActionsRunner` |
| `scripts/ci/Install-CiBrowsers.ps1` | Chromium for the current user |

## Checksums

The installer reads the official `actions/runner` release and accepts the asset only from `https://github.com/actions/runner/releases/download/`. It verifies SHA256 before extraction. If the release API has no digest, pass `-ExpectedSha256` from the official runner setup page. An unchecked download is rejected.

`-VerifyDownloadOnly` downloads, verifies and deletes the archive. It does not register a runner.

## Registration token

When `gh` can call the organisation runner APIs, the installer requests a short-lived registration token, passes it to `config.cmd`, and drops it from memory. It is not written to a file. Do not enable PowerShell transcription for this step. Local administrators can still see process arguments, so run setup on a trusted machine and not inside a CI job.

If the current login cannot create a runner group limited to this repository, the script stops before `config.cmd` and prints the manual path:

1. Sign in as an UMBFY organisation owner.
2. UMBFY organisation → Settings → Actions → Runners.
3. Create runner group `umbfy-ci-windows` with selected repository `UMBFY.Umbraco.Ecosystem` only, where the plan supports groups.
4. New self-hosted runner → Windows → x64.
5. Use the displayed commands in `C:\UMBFY\ActionsRunner` with name `umbfy-windows-01`, label `umbfy-ci` and group `umbfy-ci-windows`.
6. Do not paste the token into chat, files or logs.

Do not register an unrestricted organisation runner. Labels are not an access boundary.

## Service account

`Install-RunnerService.ps1` without `-Apply` only explains the administrator steps. `-Apply` must be run from an elevated PowerShell 7 session and reads `UMBFY_CI_SERVICE_PASSWORD` from the process environment. It creates local user `UMBFY-CiRunner` when missing. That user is not an administrator.

The account needs:

- Log on as a service
- Read and execute on `C:\UMBFY\ActionsRunner`
- Its own Playwright browser cache (`Install-CiBrowsers.ps1` while logged in as that account, or an equivalent profile install)

Do not disable the firewall, TLS validation or Windows security. Do not forward router ports to this machine.

## Queued or offline jobs

Run `scripts/ci/Invoke-RunnerTroubleshooting.ps1`. A queued job waits until this runner is Idle and the job labels match `self-hosted`, `Windows` and `umbfy-ci` (MADNATX / org customer runner). Confirm the runner group includes this repository. Inspect `_diag` locally and redact tokens before sharing. Do not restart unrelated services or kill unrelated `dotnet` processes.
