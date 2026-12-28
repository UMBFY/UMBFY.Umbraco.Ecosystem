# Content Studio — owner runtime validation guide

> Captured **2026-12-04 (Asia/Calcutta)** against integration branch `feature/ai-content-automation`
> (tip includes #402 / Content Studio **0.3.10**). Screenshots are from a **real** disposable Umbraco 18
> HTTPS validation host (`https://127.0.0.1:44372`), signed-in as the unattended admin. No fabricated UI images.
>
> Formal M3 release remains **NOT READY** while OD-02 / OD-11 are Proposed. This guide is for **technical QA**.

## What this guide covers

1. How to run the same validation yourself (Windows or Linux).
2. Screenshots of the signed-in Content Studio surfaces that already load on a clean host.
3. What is still skipped until you add document types, OpenAI package, and Data Protection attestation.

## Screenshots from this run

### 0. Backoffice login (HTTPS)

![Login](media/owner-guide/00-login.png)

Umbraco / UMBFY login at `/umbraco/login`. **Use HTTPS** — OpenIddict returns **ID2083** on plain HTTP.

Disposable unattended credentials used in this agent (do **not** use in production):

- Email: `admin@local.test`
- Password: set via `Umbraco__CMS__Unattended__UnattendedUserPassword` / `UMBFY_CI_ADMIN_PASSWORD` (default disposable value in `Run-ValidationHost.ps1 -Unattended`).

### 1. Content Studio dashboard (Content section)

![Dashboard](media/owner-guide/01-dashboard.png)

Path: **Content → Content Studio**. Tabs include Overview, All content, Health & SEO, **Proposals**, **AI history**, Schema.

This clean host had **no document types** yet, so the Overview empty state is expected:
“No document types are registered in this Umbraco installation yet.”

### 2. AI providers (Settings)

![AI providers](media/owner-guide/02-ai-providers.png)

Path: **Content Studio → AI connectors** (the picture shows the older place in Settings).

Observed on this host:

1. **Data Protection key-ring attestation** missing → credential operations blocked until
   `UMBFY:ContentStudio:Ai:DurableKeyRingAttested` is set for a durable shared key ring.
2. **No AI provider package installed** in the Web host graph → install
   `UMBFY.Umbraco.ContentStudio.AI.OpenAI` (or add the project reference) and restart.

### 3. Semantic mappings (Settings)

![Semantic mappings](media/owner-guide/03-mappings.png)

Path: **Settings → Content Studio mappings** (or the mappings dashboard alias). Empty until document/element types exist.

## Quick start (recommended)

Branch: `feature/ai-content-automation`.

### A. Automated suites (no browser)

```bash
cd /path/to/UMBFY.Umbraco.Ecosystem
git fetch origin feature/ai-content-automation
git checkout feature/ai-content-automation

# Optional disposable SQL (password via env only — never commit)
export MSSQL_SA_PASSWORD='…'
./scripts/content-studio-validation/Start-ContentStudioSqlServer.sh --reuse
# exports CONTENT_STUDIO_SQLSERVER_CONNECTION

./scripts/Run-ContentStudio-Validation.sh
# or on Windows with PowerShell 7:
# ./scripts/Run-ContentStudio-Validation.ps1 -Channel 18 -Database SqlServer -FakeProvider
```

### B. HTTPS validation host + Playwright screenshots

```bash
# 1) Dev HTTPS certificate (Linux may need SSL_CERT_DIR — see https://aka.ms/dev-certs-trust)
dotnet dev-certs https --trust
export SSL_CERT_DIR="$HOME/.aspnet/dev-certs/trust:/usr/lib/ssl/certs${SSL_CERT_DIR:+:$SSL_CERT_DIR}"

# 2) Unattended host on HTTPS (PowerShell)
# ./scripts/Run-ValidationHost.ps1 -Channel 18 -Unattended
#
# Or bash equivalent: set ASPNETCORE_URLS to include https://127.0.0.1:44372,
# ConnectionStrings__umbracoDbDSN to a disposable SQLite file, and Unattended* env vars
# (see scripts/Run-ValidationHost.ps1 -Unattended block).

# 3) Playwright Content Studio project
export UMBFY_CI_BASE_URL='https://127.0.0.1:44372'
export UMBFY_CI_EVIDENCE="$PWD/artifacts/owner-guide-evidence"
export UMBFY_CI_ADMIN_EMAIL='admin@local.test'
export UMBFY_CI_ADMIN_PASSWORD='…'   # same as unattended password
export UMBFY_CI_UMBRACO_CHANNEL=18
mkdir -p "$UMBFY_CI_EVIDENCE"
cd tests/ci/ui && npm ci && npx playwright install chromium
npx playwright test --project=chromium-content-studio
```

Screenshots land under `$UMBFY_CI_EVIDENCE/screenshots/`.

### C. Full AI Studio → apply → revert (owner machine)

Requires after B:

1. Document types + at least one content node (Starter Kit import or custom fixtures).
2. `UMBFY.Umbraco.ContentStudio.AI.OpenAI` installed on the host.
3. Durable Data Protection keys + `UMBFY:ContentStudio:Ai:DurableKeyRingAttested=true`.
4. Connection + consent + semantic mappings configured in Settings.
5. Optional: `UMBFY_CI_DOCUMENT_KEY` / `UMBFY_CI_PROPOSAL_ID` for deeper Playwright steps in
   `content-studio-e2e.spec.ts`.

Then use fake-provider / deterministic HTTP for unpaid CI, or
[OPENAI-OWNER-SMOKE-M3.7.md](OPENAI-OWNER-SMOKE-M3.7.md) for BYOK (budget required; never commit keys).

## Results from this agent run

| Step | Result |
| --- | --- |
| Checkout `feature/ai-content-automation` @ #402 tip | **PASS** |
| Disposable SQL `umbfy-cs-m37b-sql` :14333 | **PASS** (reused) |
| HTTPS unattended Umbraco 18 host `:44372` | **PASS** (`/umbraco` HTTP 200) |
| Playwright `chromium-content-studio` | **PASS** 4 / **SKIP** 3 (no document/proposal keys) |
| Screenshots login / dashboard / AI providers / mappings | **PASS** (this doc) |
| AI Studio generate → apply → revert on content | **NOT RUN** (empty install; OpenAI package not in host; DP attestation missing) |
| Real OpenAI BYOK | **NOT RUN** |

## Related docs

- [REAL-WEBSITE-PILOT.md](REAL-WEBSITE-PILOT.md) — disposable HTTPS site with real content, OpenAI discovered, DP attested, mappings, AI Studio readiness
- [M3-7-LOCAL-VALIDATION.md](M3-7-LOCAL-VALIDATION.md)
- [VALIDATION-EVIDENCE-M3.7B.md](VALIDATION-EVIDENCE-M3.7B.md)
- [OPENAI-OWNER-SMOKE-M3.7.md](OPENAI-OWNER-SMOKE-M3.7.md)
- [scripts/content-studio-validation/README.md](../../../scripts/content-studio-validation/README.md)
