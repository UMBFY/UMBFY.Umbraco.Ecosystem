---
name: validate-change
description: How to prove a change works before committing or pushing in UMBFY.Umbraco.Ecosystem. Build commands, which tests to run on Umbraco 17 and 18, generated files to regenerate or revert, client builds, and real-host validation (start the host, import a starter kit, check schema and rendered HTML). Use before every commit/PR and whenever asked to verify, test or validate.
---

# Validate a change

**Start with `scripts/verify.sh`.** It maps the changed files to packages/areas and runs sections 1–3 below
automatically (clients, .NET tests on Umbraco 18 and 17, architecture tests, hygiene, noise clean-up), writing
`artifacts/verify/summary.md`. Paste its summary into the PR's Validation section. The sections below explain what it
does and how to run pieces by hand; section 4 (real host) is still manual.

```bash
scripts/verify.sh --plan           # what will run
scripts/verify.sh                  # against the closest base (feature/starter-kit or develop)
scripts/verify.sh --base origin/develop --all --sdk-override
```

CI runners can be unavailable (the org's GitHub Actions has been billing-blocked: jobs end in ~2 s with
`runner_id: 0`). **Local validation is the evidence**; record what you ran in the PR's Validation section.

## 0. Environment

- `global.json` pins SDK `10.0.302` (`latestFeature`). If your machine only has an older 10.0 SDK, override it
  temporarily for the build and **restore it before committing** (`git checkout global.json`). Never commit a change
  to it unless the SDK pin itself is the change.
- Node 22+ for clients. PowerShell scripts in `scripts/` wrap the same steps (`Build-Ecosystem.ps1`,
  `Test-Ecosystem.ps1`, `Run-ValidationHost.ps1 [-Channel 17]`, `Pack-Extension.ps1`, `Validate-Package.ps1`).

## 1. Client (when `Client/` or shared backoffice changed)

```bash
npm ci
npm run build:<package>          # build:starter-kit, build:hub, build:content-guard, …
npm run lint && npm run check && npm test
```

Stale assets after switching branches: delete the project's `obj/` and `wwwroot/App_Plugins/` output and rebuild.

## 2. .NET tests on both channels (ADR-0003)

```bash
dotnet test src/Extensions/<Name>/tests/UMBFY.Umbraco.<Name>.Tests
dotnet test src/Extensions/<Name>/tests/UMBFY.Umbraco.<Name>.Tests -p:UmbracoChannel=17
dotnet test tests/UMBFY.Umbraco.Architecture.Tests
```

Add the package's `*.Umbraco17.Tests` / `*.ArchitectureTests` projects when you touched version-sensitive code or
references; `tests/UMBFY.Ecosystem.*.Tests` for platform work.

## 3. Generated files

Regenerate, never hand-edit:

```bash
# Starter Kit variant picker catalogue (variants.generated.ts)
UMBFY_UPDATE_GENERATED=1 dotnet test src/Extensions/StarterKit/tests/UMBFY.Umbraco.StarterKit.Tests --filter VariantCatalog
# Platform copy of the Starter Kit feature catalogue
UMBFY_UPDATE_GENERATED=1 dotnet test src/Extensions/StarterKit/tests/UMBFY.Umbraco.StarterKit.Tests --filter PortalCapabilityCatalog
```

Revert build/test noise before committing (`git status` must show only intended files):

- `tests/UMBFY.Umbraco.Architecture.Tests/appsettings-schema.Umbraco.Cms.json`, `…/umbraco-package-schema.json`
- build-generated `Views/Components/*` under `src/Platform/UMBFY.Umbraco.Web` or `tests/*`
- lock-file drift (`packages.17/18.lock.json`) not caused by a dependency change
- `global.json`

## 4. Real host (schema, rendering, backoffice changes)

1. Build and run the validation host: `dotnet run --project src/Platform/UMBFY.Umbraco.Web` (or the script).
   Start once on an **existing** database (upgrade path) and, when schema changed, once **fresh** (install path).
2. Check the startup log for `UMBFY Starter Kit schema … success=True`.
3. Use a `*.test` host name so licensing treats it as development (every feature on). Locally map it with
   `curl -H "Host: site.test" http://127.0.0.1:<port>/…` or Playwright
   `--host-resolver-rules=MAP site.test 127.0.0.1:<port>`.
4. Import a kit through the backoffice API (log in, take the bearer token the backoffice sends to
   `/umbraco/management/api/v1/…`):
   `POST /umbraco/management/api/v1/umbfy/starter-kit/starter-sites` with
   `{"kitId":"blank","siteName":"QA Blank","hostname":"qa-blank.test"}`.
5. Inspect `/component-library/` HTML for the component's section; screenshot phone (390px) and desktop (1280px);
   check no horizontal overflow and no page errors.
6. Query the schema directly (see `starterkit-schema` skill) when properties/compositions changed.

Use QA credentials only from the environment (never print or commit them).

## 5. Before pushing

- Re-read the diff adversarially: secrets, debug code, unrelated files, missing changelog/docs, both channels green.
- Commit and PR conventions: `steward` skill.
