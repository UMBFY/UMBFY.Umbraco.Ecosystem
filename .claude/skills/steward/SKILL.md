---
name: steward
description: Repository conventions for commits, branches, pull requests, reviews and CI in UMBFY.Umbraco.Ecosystem, including who owns decisions (harikrishna43). Use when committing, pushing, opening or updating a PR, answering review comments, or handling CI results on a PR.
---

# Steward: commits, PRs and CI

## People

- **Owner and default reviewer:** GitHub user `harikrishna43` (owner of the UMBFY org). Request their review on every
  PR; route decisions that need an owner (merges, releases, org/billing settings, secrets) to them.
- Commits are authored as `harikrishna43 <parmar.harikrishna43@gmail.com>`. Pass it per command
  (`git -c user.name=harikrishna43 -c user.email=parmar.harikrishna43@gmail.com commit …`); do not change git config.

## Branches

- Work on a dedicated branch (`feature/…`, `fix/…`, `chore/…`, `package/…`). Never commit to `main` or `develop`.
- Starter Kit work branches from and targets the integration branch `feature/starter-kit`; ContentStudio/AI Content Automation follows the owner-approved integration policy in `AGENTS.md`.
- Inqivo V1 work branches from and targets `feature/inqivo`. Use sibling task branches such as `feature/inqivo-inq-00-foundation`, `fix/inqivo-<description>` or `chore/inqivo-<description>`; do not use `feature/inqivo/...` because `feature/inqivo` is itself a branch ref. The owner promotes completed, validated V1 to `develop` via PR. Synchronize `develop` into `feature/inqivo` by a reviewed PR as needed; never reset or commit directly to the integration branch.
- Other work targets `develop` (ADR-0006).
- Stacked PRs: retarget the upper PR to the real base **before** merging the lower one, or it merges into the stale
  branch.
- Never force-push, amend pushed commits, or rewrite shared history. Resolve conflicts with a merge commit.

## Commits

- Conventional subject: `feat(starter-kit): …`, `fix(hub): …`, `docs(architecture): …`, `chore(ci): …`.
- Body: what changed and why, as short bullets. No AI model names in commits, PRs or code.
- Never commit: secrets, private keys/PEMs, `deploy/docker/.env`, `deploy/docker/secrets/`, `global.json` overrides,
  regenerated schema JSON in `tests/UMBFY.Umbraco.Architecture.Tests`, build-generated `Views/Components/*`, or
  unrelated lock-file drift.

- A PreToolUse hook runs `scripts/guard-commit.sh` on every `git commit`; if it blocks, fix the staged files, never
  bypass it. People can opt in to the same check with `git config core.hooksPath .githooks`.

## Pull requests

- Open as **draft**, reviewer `harikrishna43`.
- Body follows `.github/pull_request_template.md`: **Summary / Package impact / Validation / Dependency boundaries**.
  Validation lists what actually ran (paste the `scripts/verify.sh` summary; add host checks) and what did not.
- Self-review with `umbfy-review` before marking ready.
- Refer to PRs as `UMBFY/UMBFY.Umbraco.Ecosystem#N`.
- **Never** merge, enable auto-merge, tag, publish to NuGet, or deploy. Those are the owner's actions.

## CI

- If every job fails within seconds with `runner_id: 0`, it is the org's Actions billing block, not the change:
  post **one** comment on the PR saying so (and what was validated locally), then do not repeat it.
- A real failure is reproduced locally first, fixed in the PR, and validated before pushing. Never skip, disable or
  quarantine a test to get green; never push empty commits to re-trigger CI.

## Reviews

- Small, local asks (nits, renames, a test): implement, push, resolve the thread.
- Larger or design-level asks: reply with a proposal and let the owner decide.
- Bot findings are claims: verify a real path to failure before changing code; explain on the thread when not fixing.
