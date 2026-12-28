---
name: content-studio-delivery
description: Run a bounded agent-assisted ContentStudio development cycle from an owner-approved Ready issue through implementation, verification, self-review and a draft PR. Use when asked to automate or coordinate ContentStudio engineering tasks, not for live content publishing.
---

# Deliver a ContentStudio issue

## Preconditions

Read `AGENTS.md`, `CLAUDE.md`, `REVIEW.md`, `docs/packages/ContentStudio/DELIVERY-PLAN.md`, `ISSUE-BACKLOG.md`, `QA-TEST-PLAN.md`, and ADR-0018. Owner has marked a **single** issue `Ready`; dependencies and public decisions are resolved. No unattended runner is implied by this skill. If a user has not authorised development or no issue is Ready, propose a slice and wait rather than coding.

## Controlled loop

1. **Select:** Choose the highest-priority Ready issue with dependencies satisfied. Repeat its acceptance criteria, exclusions, affected data and exact QA plan.
2. **Prepare:** Consult `pkg-content-studio` and any relevant existing package skill. Create a dedicated branch per `steward`; never work on `develop`/`main` directly. For Starter Kit-specific integration follow its integration branch policy.
3. **Implement:** Make the smallest coherent change with tests, no speculative broad refactor. New permissions, schema or contract changes require an approved design first.
4. **Verify:** Use `content-studio-qa`, `validate-change`, `umbfy-review` and local `scripts/verify.sh`; report both Umbraco channels. A billing-blocked Actions run is not evidence of passing tests.
5. **Review:** Self-review against rule IDs and acceptance criteria. Fix confirmed findings; for substantive architectural disputes stop for owner direction.
6. **Handoff:** Open a **draft** PR to `develop` with Summary, Package impact, Validation, Dependency boundaries; request `harikrishna43` review. Record follow-up tasks, remaining risks and issue state; do not auto-merge.

## Stop and ask

Stop on missing issue approval, ambiguous customer-site scope, provider credentials not authorised for the task, changes to public contracts/ADRs, licensing/product decisions, data retention/privacy decisions, unrelated worktree changes that cannot be preserved, missing required test environment, requested test bypass or merge/release/deploy authority.

## Automation contract for future tooling

A scheduler or CI job may trigger the same loop only with its own documented service identity, least-privilege repository permissions, concurrency limit, budget, secrets handling, audit trail and human handoff. It must never select unapproved issues, change production Umbraco content, apply proposals, publish pages, merge PRs, deploy or silently waive QA. The automation's implementation and enablement require a separate approved PR.
