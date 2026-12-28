---
name: ContentStudio implementation task
about: Define an approval-gated, testable slice for ContentStudio engineering
title: "[ContentStudio] CS-___: "
labels: []
assignees: []
---

## Status and milestone

- Status: **Proposed** (owner may change to **Ready** only after decisions/dependencies are resolved)
- Milestone: M0 / M1 / M2 / M3 / M4 / M5 / M6 / M7
- Backlog ID: CS-___
- Priority and owner: 

## Outcome and non-goals

What does a real backoffice editor see or accomplish after this change? State one vertical slice and its exclusions.

## Dependencies and decisions

- Blocking CS issue IDs and ADRs:
- Impacted content types, editors, Block Grid areas, cultures and site scopes:
- New schema/contract/licence/secret/analytics/production risks and decisions already approved:

## Acceptance tests

- [ ] User-visible outcome and negative/permission cases are demonstrable.
- [ ] No change to authored content without explicit human review, version validation and draft save.
- [ ] Both Umbraco 17 and 18; custom-site and Starter Kit fixtures when relevant.
- [ ] QA IDs from `docs/packages/ContentStudio/QA-TEST-PLAN.md` listed and exercised.
- [ ] Accessible loading/error/stale states for UI work.

## Agent instructions and handoff

Use `AGENTS.md`, `.claude/skills/content-studio-delivery/SKILL.md`, `pkg-content-studio` and `content-studio-qa`. Work on an isolated branch; open a **draft** PR targeting `develop` with actual test evidence. **Do not merge, publish, deploy or apply changes to a live customer website.**

## Verification evidence (complete in PR)

- Local commands/results, Umbraco 17/18, SQLite/SQL Server where relevant:
- Security and regression tests:
- Known gaps, reviewer decisions and screenshots if UI:
