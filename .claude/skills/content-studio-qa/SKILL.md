---
name: content-studio-qa
description: Validate or review ContentStudio features for schema correctness, permission-scoped access, proposal/apply safety, SEO score explainability, Block Grid round trips, UI accessibility and Umbraco 17/18 compatibility. Use before ContentStudio PR review or release decisions.
---

# ContentStudio QA gate

## Inputs

Read `REVIEW.md`, `docs/packages/ContentStudio/QA-TEST-PLAN.md`, `ARCHITECTURE.md`, the issue acceptance criteria and relevant ADRs. Distinguish a documented target from a test that actually passed. Use `validate-change` and `umbfy-review` for general checks.

## Review in this order

1. **Security, access and privacy:** Are read/list/score and write operations scoped to authorised site roots, subtree, cultures and capabilities? Are credentials/inputs/logs protected? Is all external data treated as untrusted?
2. **Never-change-without-review:** Does creating/scoring/generating a proposal leave Umbraco content untouched? Are user acceptance, whole-output validation, current version, permission and draft-only save enforced on every entry point (UI/API/job/CLI)? Is revert safe under concurrent edits?
3. **Schema and Block Grid:** Does each supported editor and area round-trip on Umbraco 17 and 18? Are unknown aliases/invalid settings/references rejected? Do unselected existing blocks retain identities and order?
4. **Scoring integrity:** Is each issue backed by a field/block/rule/version? Are non-applicable and unknown values excluded correctly and coverage disclosed?
5. **Reliability:** Are jobs idempotent/leased, operations bounded, provider failures isolated, migrations repeat-safe on SQLite and SQL Server, and render paths remote-call-free?
6. **UX and observability:** Keyboard, focus, labelling, loading/stale/error/empty states, job progress/cost, useful permission failures, redacted audit events.

## Produce evidence

- List changed files, threat surfaces, rules and concrete failure paths. Cite `R-CS-*` or `REVIEW.md` rule IDs with severity; avoid unverifiable style blockers.
- Run `scripts/verify.sh` (and 17/18 host tests for changed package); record exact commands, pass/fail/not-run and environment limitations.
- Execute relevant `CS-QA-*` cases from the QA plan. A failed or unrun required security/compatibility check remains a blocker to release; do not invent green results.
- Provide a short verdict: `PASS`, `NEEDS FIX` or `BLOCKED / NOT VERIFIED`, with tests, regressions, outstanding design decisions and evidence links.
- For real bugs require a regression test. Never skip/quarantine/weaken a test or make production writes to prove a feature.

If implementation conflicts with ADR-0018 or dependency boundaries, stop and request an owner-approved superseding ADR. QA cannot grant merge or deployment authority.
