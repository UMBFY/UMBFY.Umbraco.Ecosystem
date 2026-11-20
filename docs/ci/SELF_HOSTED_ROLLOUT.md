# UMBFY organisation CI rollout

## Scope and current status

This is the first implementation slice, not a claim of complete ecosystem coverage.
It adds organisation runner installation, prerequisite checks, an opt-in Windows
foundation workflow, and a disposable Umbraco smoke path with Playwright evidence.

A temporary push trigger on `feature/self-hosted-ci-testing` (for changes to
`self-hosted-windows-foundation.yml` or `scripts/ci`) runs the foundation before merge.
Remove that pilot trigger before promotion beyond this branch. The newer health,
backend, UI smoke, and regression workflows stay on `workflow_dispatch` until a
self-hosted GitHub run of the smoke path has passed.

Primary Windows-capable CI now targets labels `self-hosted`, `Windows`, `umbfy-ci`
(MADNATX). Jobs that require GitHub Actions `services:` (Redis/SQL Server Docker)
remain on `ubuntu-latest` with explicit comments — those containers cannot run on
the Windows runner. Fork pull requests are skipped on all persistent self-hosted jobs.

Initial repository: `UMBFY/UMBFY.Umbraco.Ecosystem`.
Branch: `feature/self-hosted-ci-testing`, based on `develop`.
No production deployment, public evidence site, or customer data is included.

There is no separate organisation automation repository available to this change. Reusable workflows live in this repository. A later extraction should publish them from a private repository and pin callers to a reviewed commit SHA. Do not create that repository as part of this change.

## Runner

Organisation runner, not a repository-only runner. See [RUNNER.md](RUNNER.md).

The installer creates or reuses group `umbfy-ci-windows` only when the GitHub login can limit that group to this repository. Otherwise it stops and prints the manual owner steps. It does not fall back to an organisation-wide runner.

Shared persistent runners do not provide strong isolation. A job can read files left on the machine by an earlier job. Keep production credentials off this host.

## Workflows

Manual `workflow_dispatch` only, except the temporary foundation pilot noted above:

| Workflow | What it runs |
| --- | --- |
| `self-hosted-runner-health.yml` | Tools, SDK, nuget.org, npmjs |
| `self-hosted-build-backend.yml` | Domain and architecture tests, optional broader solution filter |
| `self-hosted-ui-smoke.yml` | Disposable Umbraco 18 or 17 host and Playwright smoke |
| `self-hosted-regression.yml` | Optional backend, selected channel smoke, optional package pack |
| `self-hosted-visual-baseline.yml` | Records that no baseline is approved. Does not accept new images |
| `self-hosted-windows-foundation.yml` | Earlier bounded health and domain entry |

Scheduled execution stays disabled. The Actions UI will not list a new workflow until that file is on the default branch (`main`). Do not merge only to unlock the button.

Action versions use the repository's existing `@v4` tags. Moving the organisation to immutable SHAs is a separate change.

Only trusted maintainers should dispatch these workflows, and only on reviewed code. Manual dispatch does not make arbitrary branch code safe. Protect repository access, review third-party actions, and keep production and customer credentials off this machine. No pull-request trigger or automatic schedule is enabled. The temporary feature-branch push trigger executes the foundation checks for reviewed pilot changes.

## Proposed later repositories

Do not modify these automatically.

| Order | Repository | Notes |
| --- | --- | --- |
| 1 | `UMBFY/UMBFY.Umbraco.Ecosystem` | This change. Keep the runner group limited to it. |
| 2 | Starter Kit scenarios | Stay on `feature/starter-kit` until that branch contains these workflows. Do not merge it into this branch to make CI green. |
| 3 | `UMBFY/UMBFY-Docs` | Docs-only checks if a maintainer asks. No Umbraco host. |
| 4 | `UMBFY/UMBFY-Packages` | Issue tracker. Do not run package builds there. |
| 5 | Further private product repositories | Add each repository to `umbfy-ci-windows` explicitly after review. |

## Not in this rollout

- Organisation-wide unrestricted runner access
- Fork pull requests and `pull_request_target` execution
- Production deployment, NuGet publishing, or automatic merges
- Redis and SQL Server integration on this Windows profile
- Linux or Docker runners
- Email or Slack notifications

## Acceptance record

1. Verify the runner is Idle in GitHub.
2. Run prerequisite checks under the actual service identity when that account exists.
3. Run the foundation and smoke scripts locally with a unique evidence directory.
4. Use the temporary feature-branch push trigger to validate GitHub execution of the foundation before merging. Review the PR through normal develop/main promotion. `main` is the default branch: a new workflow_dispatch file must exist there before normal manual UI dispatch is available. Do not merge unvalidated work just to expose the dispatch button.
5. Run health, then backend, then UI smoke. Download and inspect artifacts, including screenshots.

Local execution results are in [VALIDATION.md](VALIDATION.md). A local pass is not a GitHub Actions pass. Umbraco 17 is supported by the scripts and is not claimed as executed until a channel 17 run finishes.
