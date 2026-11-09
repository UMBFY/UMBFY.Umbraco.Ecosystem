---
name: umbfy-review
description: Review a change, branch or PR in UMBFY.Umbraco.Ecosystem against the repo's rules (REVIEW.md), the ADRs and the package invariants, run the automated checks, and report verified findings by severity. Use when asked to review, audit, check a PR, assess readiness to merge, or before opening a PR on your own work.
---

# UMBFY review

The rubric is [REVIEW.md](../../../REVIEW.md). This skill is the procedure.

## 1. Scope the change

```bash
git fetch origin <base>                     # feature/starter-kit or develop
git diff --stat origin/<base>...HEAD
scripts/verify.sh --plan --base origin/<base>    # which packages/areas changed and what will be checked
```

For a GitHub PR, read its description and existing review threads first; don't repeat resolved points.

## 2. Load context for each touched area

| Touched | Load |
| --- | --- |
| `src/Extensions/<Name>` | `pkg-<name>` skill (+ `starterkit-component` / `starterkit-schema` for Starter Kit) |
| `src/Shared` | `pkg-shared` |
| `src/Ecosystem` | `ecosystem-platform` |
| licensing anywhere | `umbfy-licensing` |
| `deploy/docker` | `docker-deploy` |
| project references, new projects | `umbfy-architecture` |

Read the relevant ADRs when a rule's reason matters to the finding.

## 3. Run the automation

```bash
scripts/verify.sh --base origin/<base>            # affected tests on Umbraco 18 + 17, architecture, hygiene, drift
```

Its failures are findings (R-TEST-*, R-HYG-*, R-ARC-*). If it cannot run something (no SDK, no Node), say so in the
report; never claim a check passed that did not run.

## 4. Read the diff against the rubric

Go file by file. For each candidate finding:

1. Name the rule (`R-…`).
2. Trace a **concrete path**: real caller or input → wrong result. If you can't, it's a question or a nit, not a bug.
3. Check it isn't already handled elsewhere in the diff or by an existing guard.
4. Propose the smallest fix.

Prioritise the categories in REVIEW.md order: security → architecture → data/upgrades → behaviour → tests →
consistency → hygiene. Also check the change does what its description claims, with nothing missing (docs,
changelog, both channels, kits/importer for Starter Kit components).

## 5. Report

```text
Verdict: Ready | Ready after fixes | Not ready
Checks run: <verify.sh summary, counts per channel; anything not run and why>

Blocker
- [R-SEC-4] path/File.cs:123: <what breaks>. Path: <input → result>. Fix: <smallest change>.
Major
- …
Minor / Nit
- …
```

Order by severity, then by file. Keep nits short and few. When reviewing your own work before a PR, fix Blockers and
Majors first, then report what remains. When posting to GitHub, follow `steward` (one comment per thread, footer).
