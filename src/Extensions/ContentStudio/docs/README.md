# Content Studio: developer notes

Product architecture, backoffice UX, delivery plan and QA plan live in
[`docs/packages/ContentStudio`](../../../../docs/packages/ContentStudio/README.md). This page describes the code that exists.

## Layout

| Path | What |
| --- | --- |
| `UMBFY.Umbraco.ContentStudio/ContentStudioConstants.cs` | Package id, alias prefix, static asset path, API group |
| `UMBFY.Umbraco.ContentStudio/Composers/ContentStudioComposer.cs` | DI: module, Hub package registration, Hub diagnostics |
| `UMBFY.Umbraco.ContentStudio/Authorization/ContentStudioAuthorizationPolicies.cs` | The only policies Content Studio endpoints may use |
| `UMBFY.Umbraco.ContentStudio/Api/` | `GET umbfy/content-studio/status` management API endpoint |
| `UMBFY.Umbraco.ContentStudio/HubRegistration`, `HubDiagnostics` | `IUmbfyPackage` and `IUmbfyPackageDiagnosticsProvider` (Shared contracts) |
| `UMBFY.Umbraco.ContentStudio/Client/` | Lit/TypeScript/Vite backoffice client (dashboard, localization, status API client) |
| `tests/UMBFY.Umbraco.ContentStudio.Tests` | Registration, DI, Hub, authorization (in-memory host) and security convention tests |
| `tests/UMBFY.Umbraco.ContentStudio.Umbraco17.Tests` | Umbraco 17 API compatibility checks |

## Security rules for new endpoints

- Derive from `ManagementApiControllerBase` and declare `[Authorize(Policy = ContentStudioAuthorizationPolicies.…)]`.
  `ContentStudioSecurityTests` fails the build for a controller without a Content Studio policy or with
  `[AllowAnonymous]`.
- Endpoints are `GET` only until a milestone introduces reviewed writes; the security tests enforce that too, so a
  write endpoint must change the test deliberately, together with its own permission and audit design.
- Responses must not expose configuration values, secrets or content the caller cannot read.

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

## Not in 0.1.0

No options class (`UMBFY:ContentStudio`) yet: one is added with the first real setting. No persistence, background
jobs, notification handlers or third-party calls.
