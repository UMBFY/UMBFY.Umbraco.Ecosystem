# ContentStudio M0: Engineering handoff

**Status:** Operator runbook and portable project manifest only. Creating this file does not enable a controller, install a runner, apply ContentStudio content proposals, or merge PRs.

The repository already has Engineering project ID `umbraco-ecosystem` in `UMBFY.Engineering/projects/registry.yml`. This integration adds an Ecosystem-local `.umbfy/project.json` matching the [Engineering project-manifest V1 schema](https://github.com/UMBFY/UMBFY.Engineering/blob/main/automation/schemas/project-manifest.schema.json). **Machine-private identity configuration, provider bindings, credentials and runtime state stay outside git.** Existing `.umbfy/quality-gates.json` remains authoritative and must not be replaced without review.

## Work items and order

| Issue | Role | State/gate |
| --- | --- | --- |
| [CS-001](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/issues/342) | Owner decides ADR-0018, first persona, privacy/licensing scope | Human decision; not automated |
| [CS-002](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/issues/341) | Scaffold ContentStudio RCL/Lit/Vite, Hub registration and dual-channel tests | Ready for scoped agent work; code output is a draft PR |

CS-002 may scaffold an **empty, free package** without waiting for optional provider/licence decisions. It may not introduce content generation, content writes, new persisted schemas or analytics before CS-001 is resolved. No production or UMBFY website write test is permitted.

## Operator prerequisites (Windows control plane)

- An authenticated clean local clone of `UMBFY/UMBFY.Umbraco.Ecosystem` on `develop`, with `git status --short` reviewed before work.
- Latest approved `UMBFY/UMBFY.Engineering` checkout and native CLI. PowerShell 7, Git, GitHub CLI, .NET 10 SDK and Node 22+ are available in the **actual task worker environment**; Umbraco 17/18 restore access is verified.
- A private repository-scoped GitHub identity mapping for `harikrishna43`; verify `umbfy doctor`, never copy profile files or credentials into the repository.
- Approved `codex-wsl` provider binding in the private runtime. If a different provider is used, change the **machine-private** binding with operator approval; do not silently rewrite the repo manifest.
- The Engineering controller and independent CI worker have distinct identities. If GitHub Actions is billing-blocked, `umbfy/ci-required` exact-SHA status must be certified rather than treating absent Actions jobs as green.

## Step 1: Preview only

Run in the **Ecosystem checkout**, after the manifest PR is merged and the working tree is clean:

```powershell
umbfy version
umbfy repo
umbfy project inspect
umbfy init
umbfy issues --source github
umbfy agent auto doctor
umbfy ci doctor
```

Review resolved repository, base branch `develop`, issue #341 eligibility, local gate plan, worker identity, SDK and git status. If a gate/identity/branch is wrong, stop and fix that configuration; never make the issue pass by skipping a test.

## Step 2: Register, still not autonomous

```powershell
umbfy init --apply
umbfy project inspect
umbfy agent auto doctor
```

Registration is not a grant to run unattended jobs; `.umbfy/project.json` deliberately sets `automation.enabled=false`. The operator must separately supply the **private** `--identity-config` mapping and explicitly authorise automation. Do not run `umbfy agent auto start` until that grant and both quality-gate/CI paths are ready: the CLI may auto-onboard/enable a repository when `start` is invoked from its checkout.

## Step 3: Explicitly authorise one governed run

After reviewing the preview, task #341 and private identity configuration, the **owner** should prefer a **targeted, governed** execution from the authorised checkout:

```powershell
umbfy run 341 --source github
```

Confirm the installed CLI supports this syntax with `umbfy help` and that its runtime, GitHub identity and validation gates are configured first. This avoids accidentally selecting an unrelated Ready issue. If instead choosing unattended selection, `umbfy agent auto start --once --identity-config <private-path>` can register/enable automation as documented by Engineering; first inspect the entire eligible queue and explicitly approve that wider action. Neither command is run by this PR.

Expected lifecycle: GitHub Ready issue → isolated task checkout → `new-package` generator → client and .NET builds/tests on 17 and 18 → architecture/QA review → draft PR to `develop` → immutable head CI evidence → **human merge**. Any missing toolchain, denied access, bad branch, malformed task or skipped gate is a blocker; no optimistic success status.

## Step 4: Validate the output

On the exact proposed PR head, require:

- `scripts/verify.sh` with both channels (or equivalent PowerShell); captured build/test summary.
- Fresh Umbraco 17 and 18 host with authorised and unauthorised backoffice users; Hub registration and Lit/Vite entrypoint rendered correctly.
- No new ContentStudio content writes, schema migrations, provider credentials or auto-publication.
- No sibling-package code dependencies; package metadata, root solution/Web references and workspace lockfile remain consistent.
- Reviewer and QA evidence cite `REVIEW.md` and `docs/packages/ContentStudio/QA-TEST-PLAN.md`.

If CI is unavailable due to GitHub Actions billing, do not claim green. Resolve the independent CI setup and exact-SHA status, or leave the draft PR blocked. The owner alone merges or deploys.

## Rollback/disable

If an operator already enabled the controller, use `umbfy agent auto pause` or `umbfy agent auto stop` on that control plane. Do not delete task locks, state, private identity files or generated PRs to force another run; inspect durable run evidence and require governed retry authorisation.
