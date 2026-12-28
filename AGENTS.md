# UMBFY.Ecosystem agent instructions

For every coding agent working in this repository, start with [`CLAUDE.md`](CLAUDE.md), [`REVIEW.md`](REVIEW.md), relevant [ADRs](docs/architecture/adr/README.md), and the task-specific skill under `.claude/skills/`. The existing repository policies are authoritative; this file is a compatibility entry point, not a replacement.

## Project and change rules

- Treat `UMBFY.Umbraco.Ecosystem` as a monorepo of independently installable Umbraco 17/18 extensions and separate platform services. No extension-to-extension, extension-to-Web/Core or extension-to-Hub implementation references. Shared contracts only when justified and additive.
- Work on a task branch, target `develop` unless the change is specifically Starter Kit integration (then follow the repo's `feature/starter-kit` policy), ContentStudio/AI Content Automation (then target the owner-approved `feature/ai-content-automation` integration branch), or Inqivo V1 (then branch from and target `feature/inqivo`). Open a **draft** PR and request `harikrishna43` review. Do **not** merge, enable auto-merge, tag, publish, deploy or change production settings.
- Inqivo V1 is an owner-approved long-running product stream under ADR-0006. Use sibling task branches such as `feature/inqivo-inq-00-foundation` (not `feature/inqivo/...`, which conflicts with the integration ref). Only the owner may promote the validated, completed V1 from `feature/inqivo` to `develop` by PR. Periodically synchronize `develop` into the integration branch by a reviewed PR; preserve existing history.
- Preserve all existing user work and authored content. Never put credentials, tokens, production data or proprietary prompts in code, fixtures, logs or PRs. Do not name AI models in code, docs, commits or PR text.
- Run `scripts/verify.sh` and both Umbraco channels for implementation changes; record what did and did not execute. Do not weaken tests or presume a CI billing failure is green.
- Stop for owner direction if a request changes an ADR, public contract, licensing, permissions, stored schema, production content, secrets handling or risk acceptance.

## ContentStudio planning and development

The package is `UMBFY.Umbraco.ContentStudio` under `src/Extensions/ContentStudio`. Read [`docs/packages/ContentStudio/README.md`](docs/packages/ContentStudio/README.md) before making implementation assumptions. ADR-0018/0019 are **Accepted**; follow ADR-0027 for modular AI providers and **ADR-0024**: Content Studio must remain **independent of Umbraco.AI** (no direct or transitive `Umbraco.AI` dependencies; study Umbraco.AI only as a competitive/technical reference; keep UMBFY-owned AI abstractions, providers and orchestration).

| Task | Skill |
| --- | --- |
| Design / implement ContentStudio | `.claude/skills/pkg-content-studio/SKILL.md` |
| QA, security review and validation | `.claude/skills/content-studio-qa/SKILL.md` |
| Choose an approved small issue and prepare handoff | `.claude/skills/content-studio-delivery/SKILL.md` |
| Package scaffolding, commits/PRs, generic verification | `new-package`, `steward`, `validate-change`, `umbfy-review` |

**Automation boundary:** An agent can prepare an inventory, scores, suggestions, test evidence and a draft PR. It may not unilaterally apply proposals to a customer's content, publish pages, merge PRs or deploy. Any later CLI/agent integration must enforce the same backoffice permissions, validation and review as manual operations.
