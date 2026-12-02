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
| `UMBFY.Umbraco.ContentStudio/Api/` | Status, overview, schema and inventory management API endpoints |
| `UMBFY.Umbraco.ContentStudio/HubRegistration`, `HubDiagnostics` | Shared Hub contracts |
| `UMBFY.Umbraco.ContentStudio/Client/` | Lit/TypeScript/Vite dashboard (Overview / All content / Schema) |
| `tests/UMBFY.Umbraco.ContentStudio.Tests` | Registration, DI, Hub, authorization, classifier, access scope |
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
```

## Not in 0.2.0

No options class (`UMBFY:ContentStudio`) yet. No persistence, background jobs, provider credentials or content writes.
