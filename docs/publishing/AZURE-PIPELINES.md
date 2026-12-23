# Publishing with Azure Pipelines

[`azure-pipelines.yml`](../../azure-pipelines.yml) publishes one package to nuget.org from a release tag. It runs
the same checks as the GitHub workflow [`release-package.yml`](../../.github/workflows/release-package.yml): tag
format, package metadata, pack (which runs the package's tests), `Validate-Package.ps1`, the public-dependency check
and exact-file selection. It adds two things the GitHub workflow does not have:

- **The owner approves every push.** The push runs in the `nuget-org` environment, which waits for an Approvals check.
- **Only commits on `main` are released.** A tag on any other commit fails before anything is built.

Use either pipeline, not both, for a given tag. If both run, the second push is skipped (`--skip-duplicate`).

## How a run goes

| Stage | What it does |
| --- | --- |
| **Build** (`ubuntu-latest`, Redis service container) | Resolves the tag, checks out exactly the tagged commit and confirms that it is on `main`. Then it verifies `PackageId`/`IsPackable`, runs `npm ci`, `Pack-Extension.ps1`, `Validate-Package.ps1` and, for anything but Shared, `Validate-ReleaseDependencies.ps1`. Finally it publishes the nupkg, any `.snupkg` and the `.build.json` as the `package` artifact, with its sha256. |
| **Publish** (deployment job, environment `nuget-org`) | Waits for approval, downloads the artifact, refuses the push if the sha256 differs from the one validated, then runs `dotnet nuget push --skip-duplicate`. |

## Two ways to start a run

1. **From a tag (automatic).** Push `<Package>/vX.Y.Z` on a commit that already contains `azure-pipelines.yml`.
2. **Manually, for a tag that already exists.** Go to **Pipelines › Run pipeline**, leave the branch on `main` and set
   **Release tag** to, for example, `Shared/v1.1.0`. The pipeline definition comes from `main`, and the package is
   built from the tagged commit. Tags made before this file existed, such as `Shared/v1.1.0` on `beab404d`, need this.

## One-time setup (owner)

1. **Pipeline:** in Azure DevOps, create or edit the pipeline so that it uses `/azure-pipelines.yml` from the GitHub
   repository `UMBFY/UMBFY.Umbraco.Ecosystem`.
2. **API key:** on nuget.org, open **API Keys › Create**.
   - Scope: *Push new package versions*.
   - Glob: `UMBFY.Umbraco.*`, or each package id on its own.
   - Expiry: 365 days at most. Put a renewal reminder in the calendar.
3. **Variable group:** under **Pipelines › Library**, create the group `umbfy-nuget-publish` with the variable
   `NUGET_API_KEY`, marked secret (the lock icon). You can link the group to Azure Key Vault instead, to keep the key
   in one place. Under **Pipeline permissions**, allow only this pipeline. Only the Publish stage reads the group, so
   the build and test steps never see the key.
4. **Environment:** under **Pipelines › Environments**, create `nuget-org` and add the check **Approvals** with
   `harikrishna43` as the approver. Give it a timeout, for example 3 days. Under **Security**, allow only this pipeline.
5. **Parallel jobs:** a new private Azure DevOps organization has no Microsoft-hosted minutes until the free grant is
   approved, or until you buy a parallel job (**Organization settings › Parallel jobs**). Without either, runs queue
   and never start.

## Publishing Shared and Hub

1. Run the pipeline manually with **Release tag** `Shared/v1.1.0`. Approve the Publish stage once Build is green.
2. Wait for `https://api.nuget.org/v3-flatcontainer/umbfy.umbraco.shared/index.json` to list `1.1.0`, usually
   5–15 minutes. Hub's dependency check fails until it does.
3. Tag Hub on `main` and push the tag: `git tag Hub/v1.0.0 origin/main && git push origin Hub/v1.0.0`. If that commit
   contains this file, the tag starts the run. Otherwise run the pipeline manually with `Hub/v1.0.0`.

## What it does not do

- **It creates no GitHub Release.** The GitHub workflow does that. Once Actions can run again, re-running its failed
  job for the same tag skips the push (`--skip-duplicate`) and creates the release.
- **It never moves or deletes tags, and never publishes without approval.** A version that is pushed once can never be
  pushed again: nuget.org versions are immutable.
