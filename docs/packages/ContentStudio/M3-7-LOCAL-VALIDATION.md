# M3.7 / M3.7B local / owner validation commands

> Reproducible steps for Windows PowerShell and bash. Prefer these on a self-hosted or Windows machine when the cloud
> agent cannot access Docker, SQL Server, or a disposable signed-in host.
> Package under test after M3.7 / M3.7B hardening: Content Studio **0.3.10**.
>
> **Owner screenshot guide (HTTPS host):** [OWNER-RUNTIME-VALIDATION-GUIDE.md](OWNER-RUNTIME-VALIDATION-GUIDE.md).
>
> **M3.7B orchestrator:** [`scripts/Run-ContentStudio-Validation.ps1`](../../../scripts/Run-ContentStudio-Validation.ps1)
> (Windows) and [`scripts/Run-ContentStudio-Validation.sh`](../../../scripts/Run-ContentStudio-Validation.sh) (bash).
> SQL helpers: [`scripts/content-studio-validation/`](../../../scripts/content-studio-validation/).
> Evidence master: [VALIDATION-EVIDENCE-M3.7B.md](VALIDATION-EVIDENCE-M3.7B.md).

## 0. Secrets and env (never commit)

```powershell
# Disposable SQL Server (example — use your own connection; do not paste into PRs)
$env:CONTENT_STUDIO_SQLSERVER_CONNECTION = 'Server=tcp:127.0.0.1,14333;User Id=sa;Password=***;TrustServerCertificate=True;Initial Catalog=cs_m37_qa'

# Playwright / host evidence
$env:UMBFY_CI_BASE_URL = 'https://site.test:44361'   # or http://127.0.0.1:5000 with Host header mapping
$env:UMBFY_CI_EVIDENCE = 'D:\umbfy-evidence\m3.7'     # required by playwright.config.ts
$env:UMBFY_CI_ADMIN_EMAIL = '***'
$env:UMBFY_CI_ADMIN_PASSWORD = '***'
$env:UMBFY_CI_UMBRACO_CHANNEL = '18'
# Optional for AI Studio / review smokes:
# $env:UMBFY_CI_DOCUMENT_KEY = '<guid>'
# $env:UMBFY_CI_PROPOSAL_ID = '<guid>'
# $env:UMBFY_CI_SEED_MANIFEST = '...\seed.json'   # required by older backoffice.spec.ts helpers
```

```bash
export CONTENT_STUDIO_SQLSERVER_CONNECTION='Server=...'
export UMBFY_CI_BASE_URL='http://127.0.0.1:5000'
export UMBFY_CI_EVIDENCE="$PWD/artifacts/m3.7-evidence"
export UMBFY_CI_ADMIN_EMAIL='***'
export UMBFY_CI_ADMIN_PASSWORD='***'
export UMBFY_CI_UMBRACO_CHANNEL=18
mkdir -p "$UMBFY_CI_EVIDENCE"
```

## 1. Pack extensions

```powershell
./scripts/Pack-Extension.ps1 -Name ContentStudio
# Or SkipClientBuild-style direct pack (after npm build):
dotnet pack src/Extensions/ContentStudio/UMBFY.Umbraco.ContentStudio/UMBFY.Umbraco.ContentStudio.csproj -c Release -p:SkipClientBuild=true -o artifacts/packages/ContentStudio
dotnet pack src/Extensions/ContentStudio/UMBFY.Umbraco.ContentStudio.AI.Abstractions/UMBFY.Umbraco.ContentStudio.AI.Abstractions.csproj -c Release -o artifacts/packages/ContentStudio.AI.Abstractions
dotnet pack src/Extensions/ContentStudio/UMBFY.Umbraco.ContentStudio.AI.OpenAI/UMBFY.Umbraco.ContentStudio.AI.OpenAI.csproj -c Release -o artifacts/packages/ContentStudio.AI.OpenAI
```

Helper scripts (repo):
- M3.7B full orchestrator: [`scripts/Run-ContentStudio-Validation.ps1`](../../../scripts/Run-ContentStudio-Validation.ps1) /
  [`.sh`](../../../scripts/Run-ContentStudio-Validation.sh) (pack, tests, optional SQL/host/Playwright; fake provider default).
- Legacy M3.7 automated suites only: [`scripts/Run-ContentStudio-M37-Validation.sh`](../../../scripts/Run-ContentStudio-M37-Validation.sh).

## 2. Automated suites (both channels)

```bash
dotnet test src/Extensions/ContentStudio/tests/UMBFY.Umbraco.ContentStudio.Tests -c Release -p:SkipClientBuild=true
dotnet test src/Extensions/ContentStudio/tests/UMBFY.Umbraco.ContentStudio.Umbraco17.Tests -c Release -p:SkipClientBuild=true -p:UmbracoChannel=17
dotnet test src/Extensions/ContentStudio/tests/UMBFY.Umbraco.ContentStudio.AI.OpenAI.Tests -c Release -p:SkipClientBuild=true
npm run check --workspace @umbfy/umbraco-content-studio
npm run test --workspace @umbfy/umbraco-content-studio
npm run build --workspace @umbfy/umbraco-content-studio
dotnet test tests/UMBFY.Umbraco.Architecture.Tests -c Release -p:SkipClientBuild=true
```

SQL Server (only when connection set):

```bash
dotnet test src/Extensions/ContentStudio/tests/UMBFY.Umbraco.ContentStudio.Tests -c Release -p:SkipClientBuild=true --filter ContentStudioSqlServerSchemaTests
```

## 3. Validation host (17 / 18)

```powershell
./scripts/Run-ValidationHost.ps1 -Channel 18
# separate terminal / machine:
./scripts/Run-ValidationHost.ps1 -Channel 17
```

Use a `*.test` hostname so licensing treats the host as development. Map with browser
`--host-resolver-rules=MAP site.test 127.0.0.1:<port>` or curl `-H "Host: site.test"`.

## 4. Fake-provider E2E (no real OpenAI key)

On a disposable host with Content Studio installed:

1. Settings → AI providers: ensure registry lists fake/test provider **or** use OpenAI package with a **mock** egress
   only in automated tests (do not point production at mocks).
2. In-process coverage already exercises fake provider + fake HTTP (see unit suites). For UI: create a connection that
   never leaves the lab network; run generate → review → apply → revert on disposable content.
3. Record PASS/FAIL with scrubbed screenshots under `$UMBFY_CI_EVIDENCE` — do not invent evidence.

## 5. Playwright Content Studio

```bash
cd tests/ci/ui
npm ci
npx playwright install chromium
# requires UMBFY_CI_BASE_URL + UMBFY_CI_EVIDENCE (+ admin env vars)
npx playwright test --project=chromium-content-studio
```

Specs: `tests/ci/ui/specs/content-studio.spec.ts` (smoke) and `content-studio-e2e.spec.ts` (full flow when
`UMBFY_CI_DOCUMENT_KEY` is set). Helpers: `tests/ci/ui/helpers/content-studio.ts`.

## 6. Multi-node sketch (owner / self-hosted)

Scripted harness: [`scripts/content-studio-validation/Run-ContentStudio-MultiNode.ps1`](../../../scripts/content-studio-validation/Run-ContentStudio-MultiNode.ps1).

1. Shared SQL Server database; identical Content Studio schema version.
2. Shared Data Protection key ring (`CONTENT_STUDIO_DP_KEYS_PATH`; [DATA-PROTECTION-RUNBOOK.md](DATA-PROTECTION-RUNBOOK.md)).
3. Two host instances (different `node` ids); both run the generation job worker.
4. Queue a job on node A; confirm only one lease owner runs it; cancel/recover with killed node.
5. Apply same proposal revision from two nodes → one Successful, other idempotent replay.
6. Record results; no fabricated timings. If hosts cannot start → **NOT RUN** with the exact error.

## 7. OpenAI owner smoke

Follow [OPENAI-OWNER-SMOKE-M3.7.md](OPENAI-OWNER-SMOKE-M3.7.md). Keys never in git/PRs.
