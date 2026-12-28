---
name: pkg-content-studio
description: Design or implement UMBFY.Umbraco.ContentStudio content inventory, SEO/health scoring, schema-driven proposal workflow, Block Grid composition, media and optional analytics. Use for any ContentStudio package change.
---

# Build ContentStudio safely

## Read before editing

1. `CLAUDE.md`, `AGENTS.md`, `REVIEW.md` and `docs/architecture/adr/0018-content-generation-schema-driven-byok.md` (status is Proposed; request an owner decision before implementation if still Proposed).
2. `docs/packages/ContentStudio/ARCHITECTURE.md`, `DELIVERY-PLAN.md`, `QA-TEST-PLAN.md` and the specific Ready issue in `ISSUE-BACKLOG.md`.
3. For package scaffolding load `new-package`; for a Starter Kit schema contribution load `starterkit-schema`; for a public Shared contract load `pkg-shared`; for changes to release/licensing load `umbfy-licensing`.

## Architecture and code location

- Independent `src/Extensions/ContentStudio/UMBFY.Umbraco.ContentStudio` (M0 foundation exists; see its `docs/README.md` for layout and endpoint security rules). Package references Umbraco and Shared contracts; Hub is a dependency, not a code reference; no sibling/Web/Core references.
- Backend responsibilities: `Discovery/`, `Scoring/`, `Proposals/`, `Providers/`, `Authorization/`, `Api/`, `Persistence/`, `Jobs/`, `Integration/`. These are proposed groupings; adapt to actual scaffold, do not create empty folders prematurely.
- UI: Lit/TypeScript/Vite in `Client/`, output `/App_Plugins/UMBFY.ContentStudio/`, follow existing extension registration patterns.
- Derive capabilities from real content types/editor configuration, not hard-coded Starter Kit aliases. Unknown editors are unsupported, never guessed.
- Block Grid candidates must use allowed element/settings types and areas with valid constraints. Keep unchanged block keys, ordering, culture and settings. Validate complete candidate before touching content.
- Pure, versioned explainable rule engine for content and SEO health. `Not applicable`, `Unknown` and `Permission denied` stay distinct. Never describe a score as actual search ranking.
- External provider usage is optional BYOK, behind an adapter, with Data Protection, egress limits, bounded cost and no secrets in logs/responses. External calls only in authorised background/backoffice work, not render paths.
- Apply only per-field/per-block **explicitly human-accepted** proposals through native Umbraco services. Recheck authorization and optimistic version, draft save only, record audit, support safe revert. Never auto-publish.
- No analytics identity tracking. Optional aggregate connectors follow explicit opt-in, consent, quota, retention and source caveats.

## Implement one vertical slice

1. Confirm issue `Ready`, prerequisites resolved, scope/culture/permissions and exact acceptance criteria.
2. Identify existing idioms to reuse, especially package migrations, Shared registration, management APIs and client extension points.
3. Add positive/negative tests first or alongside the smallest complete change. Test both Umbraco 17 and 18, plus custom content types without Starter Kit.
4. Use `content-studio-qa` and `umbfy-review`; run `scripts/verify.sh`; report the actual output and gaps.
5. Update package docs/changelog when user-visible behaviour changes; make a **draft** PR through `steward`. Stop on ADR/contract/security/product ambiguity instead of inventing a policy.

## Never do

- Write content on scan, score, generation or proposal creation.
- Generate raw Block Grid JSON without schema/editor round-trip validation.
- Assume the UMBFY CLI has commands for ContentStudio; inspect its real contract before proposing a CLI adapter.
- Bypass native Umbraco permissions, content workflows, Content Guard or publication controls.
- Auto-merge, enable auto-publish or connect customer production as a test site.
