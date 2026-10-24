# UMBFY organisation CI rollout

## Scope and current status

This is the first implementation slice, not a claim of complete ecosystem coverage.
It adds organisation runner installation, prerequisite checks and an opt-in Windows
foundation workflow. A temporary push trigger on `feature/self-hosted-ci-testing`
(for changes to this workflow or scripts/ci) runs the foundation before merge.
Remove that pilot trigger before promotion beyond this branch. Existing Linux workflows are preserved. Their Redis/SQL service
containers cannot simply be moved to this Windows profile.

Initial repository: `UMBFY/UMBFY.Umbraco.Ecosystem`.
Branch: `feature/self-hosted-ci-testing`, based on `develop`.
No production access, deployment, public execution or customer runner hosting is included.

## Set up the Windows host

Use a dedicated Windows x64 machine/VM where practical. Install Git, PowerShell 7.2+,
Node.js 22+ (24 matches current CI), GitHub CLI and the .NET SDK resolved by global.json
(currently 10.0.302 with latestFeature roll-forward). Retain sufficient free SSD space;
the check enforces a 20 GiB floor, while 100 GiB headroom is a practical starting target.
Disable sleep during runner operating hours. Do not expose inbound runner ports.

Check out this branch on that machine and run from PowerShell 7:

```powershell
./scripts/ci/Test-RunnerPrerequisites.ps1 -RequireGitHubCli
gh auth login
./scripts/ci/Install-OrganisationRunner.ps1
```

Authenticate as an authorized UMBFY organisation administrator. The installer downloads
the official Windows x64 runner and requires a SHA256 asset digest. If the release API
omits its digest, obtain the checksum from GitHub's official runner setup/release page
and supply `-ExpectedSha256`; the script never accepts an unchecked download.

Registration tokens are held in memory and passed to the supported config command.
Do not use debug tracing/transcription during setup. Local administrators can inspect
process arguments; the host must already be trusted. Run setup separately from CI jobs.
Do not leave your personal gh login in the runner service account's profile.

The installer refuses existing directories. If registration fails, inspect that
directory and complete configuration manually rather than overwriting it.

For an existing installation, use GitHub's displayed Windows config commands directly.
Do not duplicate registrations. For manual operation:

```powershell
Set-Location C:\UMBFY\ActionsRunner
./run.cmd
```

For service operation, run GitHub's interactive configuration from an elevated setup
session and choose a dedicated minimally privileged service identity. The installer
does not silently choose an account or store its password. Verify PowerShell 7, SDKs,
Node and later browser binaries are available to that identity. Check status through
Windows Services or `Get-Service 'actions.runner.*'`. Only control the exact service
for this runner. To remove it, stop that service and follow GitHub's Remove runner UI
and generated `config.cmd remove` command; never delete an active runner blindly.

## GitHub organisation configuration

Open organisation Settings > Actions > Runners. Limit initial access to this private
repository. Where the plan permits, use group `umbfy-ci-windows` restricted to it and
pass `-RunnerGroup umbfy-ci-windows` during registration. Otherwise use supported default
group access settings. Never assume labels provide isolation.

The connector used for this implementation does not expose organisation runner admin
endpoints. Registration/access configuration and local service setup require the host
and organisation setup session; they have not been performed by this PR.

Only trusted maintainers should dispatch this workflow and only on reviewed code.
Manual dispatch does not make arbitrary branch code safe. Protect repository access,
review third-party actions, and keep production/customer credentials off this machine.
No pull-request trigger or automatic schedule is enabled. The temporary feature-branch
push trigger executes reviewed pilot changes; pushes run the build/domain checks.

## First validation

1. Verify the runner is Idle in GitHub.
2. Run prerequisite checks under the actual service identity.
3. Run the foundation script locally with a unique evidence directory.
4. Use the temporary feature-branch push trigger to validate GitHub execution before
   merging. Review the PR through normal develop/main promotion. `main` is the default branch:
   a new workflow_dispatch file must exist there before normal manual UI dispatch is
   available. Do not merge unvalidated work just to expose the dispatch button.
5. Run health-only, then opt into build/domain tests. Download and inspect artifacts.

```powershell
./scripts/ci/Invoke-WindowsFoundation.ps1 -EvidenceDirectory "C:\UMBFY\Evidence\local-$([guid]::NewGuid().ToString('N'))"
```

No GitHub secrets are required for this bounded foundation. Package feeds currently
use repository NuGet configuration. Do not add personal feed credentials to files.

The workflow uses action major versions consistent with existing repository workflows.
Review and adopt immutable action SHAs organisation-wide as a separate controlled change.
It uses no setup actions: tools are intentionally installed and checked on the host.

## Acceptance gates and remaining development

| Gate | Evidence required | Current execution status |
|---|---|---|
| Organisation runner | Online/Idle and health workflow | NOT RUN: Windows host unavailable |
| Client checks/domain tests | Logs, TRX, summary and correct failure exit | NOT RUN: SDK/PowerShell unavailable here |
| Disposable UI host | Fresh DB, unique ports, readiness, owned-process cleanup | NOT IMPLEMENTED |
| UI evidence | Real frontend/backoffice assertions, initial/result/failure screenshots | NOT IMPLEMENTED in this foundation |
| Package/version matrix | Fresh NuGet installs for supported Umbraco channels | NOT RUN |
| Organisation expansion | Second repository passes with same conventions | NOT RUN |

Next implement a disposable validation host wrapper with per-run database/media paths,
process ownership and cleanup on cancellation. Then add isolated Playwright dependencies
with a lockfile and real frontend/backoffice tests. Existing MediaOrder visual tests are
a useful starting point, but their credential-based skips, broad URL login check, fixed
evidence paths and TLS bypass must be corrected before treating them as a release gate.

For every UI scenario capture initial/result/failure screenshots, plus desktop/tablet/
mobile frontend views where relevant. Assert persisted state and frontend behaviour.
Attach failure traces and sanitized startup logs; if no UI starts, explicitly state why
no screenshot exists. No placeholder screenshot should ever be reported as test evidence.

Roll out Starter Kit tests on its actual feature branch without merging it into this
infrastructure branch, then Content Guard, Environment Manager dual-host transfers and
Hub/licensing/portal. Keep Redis/SQL suites visibly NOT RUN until dedicated dependencies
or a Linux runner are configured; never relabel the bounded foundation as full CI.

## Operations

One runner accepts one job at a time. Keep the single-runner pilot simple. Future runners
need isolated workspaces, database files and ports; concurrency groups are repository scoped.
Artifacts are private GitHub downloads with seven-day retention and remain subject to
storage limits. Runner-local evidence has no automatic expiry in this slice: review/delete
only old UMBFY-owned evidence directories after uploading, and monitor disk space weekly.
Do not kill unrelated dotnet processes or delete arbitrary temp directories.

Inspect `_diag` locally for runner issues, but sanitize logs before sharing. Check outbound
HTTPS, matching labels/group access, service identity PATH, global.json SDK resolution,
package feed access and available disk before retrying queued/failed jobs. Do not endlessly
rerun failures without classifying application, infrastructure and flaky-test causes.

Official references:
- https://docs.github.com/en/actions/how-tos/manage-runners/self-hosted-runners/add-runners
- https://docs.github.com/en/actions/how-tos/manage-runners/self-hosted-runners/configure-the-application
- https://docs.github.com/en/actions/reference/security/secure-use
