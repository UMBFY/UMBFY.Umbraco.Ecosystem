# Content Studio: developer notes

Product architecture, backoffice UX, delivery plan and QA plan live in
[`docs/packages/ContentStudio`](../../../../docs/packages/ContentStudio/README.md). This page describes the code that exists.

## Layout

| Path | What |
| --- | --- |
| `UMBFY.Umbraco.ContentStudio/ContentStudioConstants.cs` | Package id, alias prefix, static asset path, API group |
| `UMBFY.Umbraco.ContentStudio/Composers/ContentStudioComposer.cs` | DI: module, Hub registration, discovery, inventory |
| `UMBFY.Umbraco.ContentStudio/Authorization/` | Content section policies + content start-node access scope |
| `UMBFY.Umbraco.ContentStudio/Discovery/` | Schema fingerprint, property capability classifier, Block Grid/List introspector, schema cache |
| `UMBFY.Umbraco.ContentStudio/Inventory/` | Permission-scoped content inventory (metadata only) |
| `UMBFY.Umbraco.ContentStudio/Health/` | Content health engine: `Rules/` (rule catalog), `Semantics/` (semantic property resolver), `Scoring/` (provisional policy and calculator), `Models/`, assessment service |
| `UMBFY.Umbraco.ContentStudio/Api/` | Status, overview, schema, inventory and health management API endpoints |
| `UMBFY.Umbraco.ContentStudio/HubRegistration`, `HubDiagnostics` | Shared Hub contracts |
| `UMBFY.Umbraco.ContentStudio/Client/` | Lit/TypeScript/Vite dashboard (Overview / All content / Health & SEO / Schema) and the document workspace view |
| `tests/UMBFY.Umbraco.ContentStudio.Tests` | Registration, DI, Hub, authorization, classifier, access scope, scoring, semantic mapping, health rules |
| `tests/UMBFY.Umbraco.ContentStudio.Umbraco17.Tests` | Umbraco 17 API compatibility checks |

## Security rules for new endpoints

- Derive from `ManagementApiControllerBase` and declare `[Authorize(Policy = ContentStudioAuthorizationPolicies.…)]`.
  `ContentStudioSecurityTests` fails the build for a controller without a Content Studio policy or with
  `[AllowAnonymous]`.
- Endpoints are `GET` only until a milestone introduces reviewed writes; the security tests enforce that too.
- Inventory must re-check start-node / Browse scope server-side. Never trust `siteRootKey` from the client without
  validating access.
- Responses must not expose configuration secrets or content property values.

## Caching

`SchemaSnapshotCache` is process-local and keyed by schema fingerprint. Schema definitions are not user-scoped.
Inventory responses are never cached across users.

## Build and test

```bash
npm run build:content-studio
npm run lint --workspace @umbfy/umbraco-content-studio
npm run check --workspace @umbfy/umbraco-content-studio
npm test --workspace @umbfy/umbraco-content-studio

dotnet test src/Extensions/ContentStudio/tests/UMBFY.Umbraco.ContentStudio.Tests
dotnet test src/Extensions/ContentStudio/tests/UMBFY.Umbraco.ContentStudio.Tests -p:UmbracoChannel=17
dotnet test src/Extensions/ContentStudio/tests/UMBFY.Umbraco.ContentStudio.Umbraco17.Tests -p:UmbracoChannel=17

# Boots a real Umbraco site on SQLite, without Starter Kit (about 25 seconds)
dotnet test src/Extensions/ContentStudio/tests/UMBFY.Umbraco.ContentStudio.HostTests
```

## Content health (M2)

- Rules, semantic mapping and limitations: [CONTENT-HEALTH.md](CONTENT-HEALTH.md).
- Provisional weights, statuses, thresholds and the owner approval gate: [SCORING-POLICY.md](SCORING-POLICY.md).
- Health endpoints are read-only and derive from the same permission scope as the inventory. Health responses carry
  rule ids, aliases and remediation text, not property values. Results are computed per request and not cached across
  users.
- Dashboard UI: `Client/src/components/content-studio-dashboard.element.ts` (Health & SEO tab and overview summary),
  `content-studio-health-detail.element.ts` (shared per-page findings view) and `content-studio-workspace.element.ts`
  ("Check this page" in the Content Studio tab of a document).

## Not in 0.3.0

No options class (`UMBFY:ContentStudio`) yet, so semantic mappings are not configurable per site. No persistence,
background jobs, provider credentials or content writes.

## M3 readiness (proposed, documentation only)

M3 (reviewed text proposals) is **not implemented** and ADR-0018 is still Proposed. The design and decision documents
live with the rest of the product docs in [`docs/packages/ContentStudio`](../../../../docs/packages/ContentStudio/README.md):

- [M3-ARCHITECTURE.md](../../../../docs/packages/ContentStudio/M3-ARCHITECTURE.md): end-to-end design and non-goals.
- [M3-SEMANTIC-MAPPING.md](../../../../docs/packages/ContentStudio/M3-SEMANTIC-MAPPING.md): persisting the semantic
  mappings that `Health/Semantics/SemanticPropertyResolver.cs` currently holds only in memory.
- [M3-PROVIDERS-BYOK.md](../../../../docs/packages/ContentStudio/M3-PROVIDERS-BYOK.md): provider contract, credentials,
  SSRF/egress, transmission consent.
- [M3-AI-PROVIDERS.md](../../../../docs/packages/ContentStudio/M3-AI-PROVIDERS.md) /
  [ADR-0027](../../../../docs/architecture/adr/0027-content-studio-modular-ai-providers.md): independently installable
  `ContentStudio.AI.*` packages and `AI.Abstractions` (OD-14 distribution Accepted; adapters not implemented).
- [M3-JOBS-PROPOSALS.md](../../../../docs/packages/ContentStudio/M3-JOBS-PROPOSALS.md): job and proposal state machines,
  persistence, retention.
- [M3-UI.md](../../../../docs/packages/ContentStudio/M3-UI.md): backoffice UX.
- [MARKETING-INTEGRATION.md](../../../../docs/packages/ContentStudio/MARKETING-INTEGRATION.md): optional Marketing boundary.
- [OWNER-DECISIONS.md](../../../../docs/packages/ContentStudio/OWNER-DECISIONS.md) and
  [M3-BACKLOG.md](../../../../docs/packages/ContentStudio/M3-BACKLOG.md): decisions and implementation-ready issue
  descriptions (none `Ready`).
- [VALIDATION-EVIDENCE-M2.1.md](../../../../docs/packages/ContentStudio/VALIDATION-EVIDENCE-M2.1.md): M2.1 runtime and
  package verification evidence (PASS / FAIL / BLOCKED / NOT RUN).

Until those decisions are accepted, the rules on this page stand: endpoints are `GET` only, and the package holds no
credentials, persistence or content writes.
