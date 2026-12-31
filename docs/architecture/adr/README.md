# Architecture Decision Records

Short records of decisions that shape this repository. Read the relevant ADR before changing what it covers; if a
change contradicts one, write a new ADR that supersedes it instead of silently diverging.

Most of these were **recorded retroactively** on 2026-10-25: the decisions were already in force, and each ADR says
where it came from and what enforces it.

| ADR | Decision | Scope |
| --- | --- | --- |
| [0001](0001-monorepo-independent-packages.md) | One monorepo, independently published packages | Repo |
| [0002](0002-dependency-boundaries.md) | Layered dependency boundaries, enforced by tests | Repo |
| [0003](0003-umbraco-17-18-dual-channel.md) | Umbraco 17 and 18 from one codebase (`UmbracoChannel`) | Repo |
| [0004](0004-backoffice-clients-lit-vite.md) | Backoffice UI in Lit + TS + Vite, shipped as static web assets | Packages |
| [0005](0005-hub-shell-and-shared-contracts.md) | The Hub is the shared shell; packages use Shared contracts | Hub, Shared |
| [0006](0006-branching-and-release.md) | Branching, package-scoped release tags, humans publish | Repo |
| [0007](0007-ecosystem-platform-clean-architecture.md) | Commercial platform: clean architecture, one API owns the data | Platform |
| [0008](0008-ecosystem-persistence.md) | EF Core on SQLite or SQL Server, per-provider migrations | Platform |
| [0009](0009-licensing-signed-offline-licences.md) | Signed offline licences, feature catalogue, host classes | Licensing |
| [0010](0010-licence-signing-in-key-vault.md) | Signing key in Azure Key Vault; test keys never in Production | Licensing |
| [0011](0011-starterkit-schema-as-code.md) | Starter Kit schema as code: fixed keys, idempotent, additive, stamped | Starter Kit |
| [0012](0012-starterkit-component-architecture.md) | Component = element pair + compositions + mapper + renderer + override | Starter Kit |
| [0013](0013-starterkit-theme-engine.md) | Theme recipe → semantic tokens → hashed scoped CSS | Starter Kit |
| [0014](0014-starterkit-starter-sites-blueprints.md) | Starter sites as embedded JSON blueprints | Starter Kit |
| [0015](0015-render-path-no-external-calls.md) | Render path never waits on third parties; privacy by default | Front end |
| [0016](0016-production-hosting-docker.md) | Hardened Linux Docker stack for production sites | Hosting |
| [0017](0017-html-embed-opaque-origin.md) | Third-party widget code only in an opaque-origin sandboxed frame (HTML Embed) | Starter Kit |
| [0018](0018-content-generation-schema-driven-byok.md) | Content generation: schema-driven, customer-held credentials, proposal-based (**Accepted** 2026-12-04 with 0026) | Repo, Shared, Starter Kit |
| [0019](0019-property-rules-standalone-conditional-engine.md) | Property Rules: standalone, free conditional-behaviour engine on native property guards | Repo, Property Rules |
| [0020](0020-starterkit-native-theme-persistence.md) | Starter Kit theme: native properties persist, the recipe compiles, `design` is derived | Starter Kit |
| [0021](0021-starterkit-visual-editor-contract.md) | Starter Kit visual property editors: one primitive, stable ids, server-side validation | Starter Kit |
| [0022](0022-starterkit-design-resolution.md) | Starter Kit design resolution: one ordered, property-specific model implemented by the cascade | Starter Kit |
| [0023](0023-starterkit-culture-variation.md) | Starter Kit culture variation: opt-in, one-way, pages and their text only | Starter Kit |
| [0024](0024-content-studio-independent-of-umbraco-ai.md) | Content Studio AI remains independent of Umbraco.AI — study as reference only; no direct/transitive deps — **Accepted** 2026-12-05 | Content Studio AI family |
| [0025](0025-content-studio-any-model-content-engine.md) | Content Studio is a content engine for any Umbraco site and any AI model — **Accepted** 2026-12-24 | Content Studio family, Shared |
| [0026](0026-content-studio-m3-architecture-amendments.md) | Amendments to ADR-0018 for Content Studio M3 (Shared sequencing, persistence, authz, retention, BYOK fail-closed, transmission, draft-only) — **Accepted** 2026-12-04 | Repo, Content Studio |
| [0027](0027-content-studio-modular-ai-providers.md) | Content Studio AI providers as independently installable NuGet packages + family Abstractions contract — **Accepted** (distribution 2026-12-03; credential/egress design 2026-12-04; OD-03 provider set not accepted) | Content Studio AI family |
| [0028](0028-content-studio-siwc-distribution.md) | Sign in with ChatGPT / BYOAI distribution principles — **Accepted (principles)** 2026-12-05; operational ChatGPT login still blocked on OpenAI eligibility | Content Studio AI |
| [0029](0029-content-studio-business-brand-intelligence.md) | Business and brand intelligence: structured profiles, site assignment, culture overrides, knowledge provenance — **Accepted** for M3.9.1 foundations 2026-12-05 (OD-17/OD-18) | Content Studio |
| [0030](0030-content-studio-provider-package-hosts.md) | Installing a Content Studio provider package allows the fixed host of its service — **Accepted** 2026-12-24 | Content Studio AI family |
| [0031](0031-content-studio-ai-routing-and-fallback.md) | AI models for each kind of work, and chosen models that continue when a limit is reached — **Accepted** 2026-12-24 | Content Studio AI family |
| [0032](0032-environment-manager-publishing-and-access.md) | Site Transfer publishes content and media, with separate read and deploy access and a deploy rule per target — **Proposed** 2026-12-27 | Site Transfer |
| [0033](0033-environment-manager-renamed-site-transfer.md) | Environment Manager is renamed Site Transfer; stored names and issued licences keep working — **Proposed** 2026-12-27 | Site Transfer |
| [0034](0034-starter-kit-section-style-beats-older-theme-colour.md) | A coloured Section style replaces the older "Theme colour" background; a band's buttons reach Theme default buttons — **Proposed** 2026-12-30 | Starter Kit |
| [0035](0035-ecosystem-public-pricing-route-group.md) | An anonymous, read-only `/api/public/v1` route group for the public pricing page — **Proposed** 2026-12-31 | Ecosystem platform |

Content Studio ADRs 0026–0029 were numbered 0019–0022 until that branch met `develop`, and 0024 was 0023.

## Writing a new ADR

1. Copy [0000-template.md](0000-template.md) to the next number with a short slug.
2. Status `Proposed` in the PR; `Accepted` when merged.
3. Add it to the table above. If it replaces one, mark the old one `Superseded by ADR-NNNN`.
