# Content Studio — real website OpenAI pilot (Umbraco 18)

> Disposable HTTPS pilot so the owner can paste a BYOK OpenAI key and run **Optimize SEO** on the
> **Umbraco Development** page. **No OpenAI calls from this agent.** No secrets in git.

Captured against branch `feature/content-studio-real-website-pilot-3f00` (base `feature/ai-content-automation` @
`b51ec463` / #404), Content Studio **0.3.10** + AI.OpenAI **0.1.0**.

## Running host

| Item | Value |
| --- | --- |
| Project | `src/Platform/UMBFY.Umbraco.Web` |
| HTTPS | `https://127.0.0.1:44372` |
| HTTP | `http://127.0.0.1:39829` |
| Backoffice | `https://127.0.0.1:44372/umbraco` |
| SQLite | `/tmp/umbfy-cs-pilot-18.sqlite.db` |
| Data Protection keys | `/tmp/umbfy-cs-pilot-keys` |
| DP application name | `umbfy-content-studio-pilot` |
| tmux session | `cs-pilot-host` |
| Hostname (kit) | `umbfy-pilot.test` |
| Admin email | `admin@local.test` |
| Admin password | Same as `Umbraco__CMS__Unattended__UnattendedUserPassword` env / `Run-ValidationHost.ps1 -Unattended` default disposable (never printed here) |

### Reproduce start

```bash
# Prefer fresh DB; reuse with CONTENT_STUDIO_PILOT_REUSE_DB=1
./scripts/content-studio-validation/Start-ContentStudioPilotHost.sh
# Unpaid full-path E2E (no OpenAI key): add --fake-ai / CONTENT_STUDIO_PILOT_FAKE_AI=1
# CONTENT_STUDIO_PILOT_REUSE_DB=1 CONTENT_STUDIO_PILOT_FAKE_AI=1 ./scripts/content-studio-validation/Start-ContentStudioPilotHost.sh --fake-ai
# Windows: ./scripts/content-studio-validation/Start-ContentStudioPilotHost.ps1 [-FakeAi] [-ReuseDatabase]
```

Unpaid E2E evidence (fake AI provider, worker → proposal → apply → revert):
[VALIDATION-EVIDENCE-E2E.md](VALIDATION-EVIDENCE-E2E.md). Orchestrator:
`scripts/content-studio-validation/Run-ContentStudio-E2E.mjs`.

The start script:

1. Creates `/tmp/umbfy-cs-pilot-keys` then sets `UMBFY:ContentStudio:Ai:DurableKeyRingAttested=true`.
2. Sets `UMBFY:DataProtection:ApplicationName` / `UMBFY:ContentStudio:Ai:ApplicationName` to
   `umbfy-content-studio-pilot`.
3. Allowlists `api.openai.com` and enables generation jobs with small pilot caps.
4. References OpenAI on the **Web host only** (`IncludeContentStudioOpenAi=true`; not in ContentStudio.csproj).
5. Uses `--no-launch-profile` + explicit `ASPNETCORE_URLS` (HTTPS + HTTP). Playwright: `ignoreHTTPSErrors: true`.

Optional local overlay (gitignored): `src/Platform/UMBFY.Umbraco.Web/appsettings.ContentStudioPilot.json` — prefer env.

## Package versions

| Package | Version |
| --- | --- |
| `UMBFY.Umbraco.ContentStudio` | 0.3.10 |
| `UMBFY.Umbraco.ContentStudio.AI.OpenAI` | 0.1.0 |
| Umbraco host channel | 18.1.1 |

OpenAI is a `ProjectReference` on `UMBFY.Umbraco.Web` only (MSBuild property `IncludeContentStudioOpenAi`, default
`true` for local Web). Content Studio core does **not** reference OpenAI.

## Content (Starter Kit agency + UMBFY pages)

Imported kit: **agency** (`kitId=agency`) via Management API → site root **Homepage**.

| Page | Document key | Notes |
| --- | --- | --- |
| Homepage | `723a2b20-8490-4294-9c9c-0e3176a31814` | Site root (`umbfyHome`), published |
| About Us | `1a51da2f-c35a-47bc-99c8-78f8e5a32ebb` | `umbfyPage`, published |
| Umbraco Development | `f2adc8f9-6765-4e02-b398-d6241e1b4d89` | Target for Optimize SEO, published |
| Umbraco Upgrade Services | `971f5ef0-6af6-48d5-9fae-35f56b103bdb` | published |
| Website Development | `a01e4a66-7cb7-425d-a848-50a2da99b5ea` | published (parent of services) |
| AI Solutions | `7b4720d5-54b5-4434-a2c9-d48c509f0799` | **Draft** (unpublished) |
| Blog article | `a90e62b0-f183-4acc-a6ab-14ba03093424` | `umbfyArticle`, published |
| Contact Us | `175e05af-09cd-450f-b052-3c8a6f5fb4c1` | published |

Document type for Umbraco Development: **`umbfyPage`**
(`a1000001-0008-4000-8000-000000000002`).

### Discovered property aliases (do not hardcode into product)

From Content Studio schema for `umbfyPage` (Starter Kit SEO composition):

| Role | Property alias | Editor kind |
| --- | --- | --- |
| `seoTitle` | `metaTitle` | shortText |
| `seoDescription` | `metaDescription` | longText |
| `pageHeading` | `navigationTitle` | shortText |
| (body) | `blocks` | blockGrid — not mapped for M3 text writes |

## Semantic mappings (explicit Valid)

Site-scoped to Homepage root **and** installation-default (`00000000-…`) so Settings UI (which queries empty site
root today) shows explicit rows.

| Role | Property | Status | Confidence |
| --- | --- | --- | --- |
| `seoTitle` | `metaTitle` | Valid | explicit |
| `seoDescription` | `metaDescription` | Valid | explicit |
| `pageHeading` | `navigationTitle` | Valid | explicit |

## Evidence screenshots

Under `docs/packages/ContentStudio/media/pilot/` (also `/opt/cursor/artifacts/content-studio-pilot/`):

| File | What it shows |
| --- | --- |
| [01-ai-providers.png](media/pilot/01-ai-providers.png) | OpenAI discovered; DP key ring ready / attested |
| [02-mappings.png](media/pilot/02-mappings.png) | Page (`umbfyPage`) explicit Valid SEO + heading rows |
| [03-dashboard.png](media/pilot/03-dashboard.png) | Content Studio dashboard with real inventory (28 pages) |
| [04-umbraco-development.png](media/pilot/04-umbraco-development.png) | Umbraco Development document + AI Studio tab |
| [05-ai-studio-readiness.png](media/pilot/05-ai-studio-readiness.png) | AI Studio readiness: mappings/DP/provider OK; connection missing (owner next) |

### Runtime attestation (API)

`GET …/ai/workspace/readiness?contentKey={Umbraco Development}&siteRootKey={Homepage}`:

- `providerInstalled`: **true** (OpenAI)
- `keyRingHealthy`: **true** / DP attested
- `hasWriteEligibleMappings`: **true**
- `connectionAvailable` / `credentialConfigured` / `consentRecorded`: **false** (owner)
- `supportedOperations` includes **`seo`**
- `ready`: false until connection + consent

## Owner-only steps (Optimize SEO)

Do **not** commit the API key. Budget-cap as agreed. Prefer disposable content only.

1. Open `https://127.0.0.1:44372/umbraco` — login as unattended admin (password from env / Run-ValidationHost default).
2. **Settings → Content Studio AI** — confirm OpenAI is listed and DP key ring is ready.
3. **Add connection** → provider OpenAI → paste BYOK API key once → save. Confirm the UI never echoes the secret.
4. Record **transmission consent** for the connection + Homepage site root (`content-studio-transmission-consent-v1`).
5. Confirm **Settings → Content Studio mappings** for **Page (`umbfyPage`)**: explicit Valid `seoTitle` / `seoDescription` (and `pageHeading`).
6. Open **Content → Homepage → Website Development → Umbraco Development** → tab **AI Studio**.
7. Wait until readiness is green (connection + consent). Choose operation **Optimize SEO** / `seo` (short brief).
8. **Generate** → wait for proposal → review → **Accept** one or more fields → **Apply to draft**.
9. Confirm published version unchanged; draft shows accepted values.
10. Native-edit one applied field → **Revert** → expect conflict on that field; others restore.
11. Check apply history / audit (ids/hashes only; no key material).

Full apply/revert checklist also in [OPENAI-OWNER-SMOKE-M3.7.md](OPENAI-OWNER-SMOKE-M3.7.md).

## Apply / revert checklist (owner)

- [ ] Proposal items accepted explicitly (no auto-apply)
- [ ] Apply writes **draft only** (never publish)
- [ ] Published HTML/content unchanged after apply
- [ ] Revert restores non-conflicting fields; human-edited field reports conflict
- [ ] No OpenAI key in logs, network panel responses, or git

## Related

- [DATA-PROTECTION-RUNBOOK.md](DATA-PROTECTION-RUNBOOK.md)
- [OWNER-RUNTIME-VALIDATION-GUIDE.md](OWNER-RUNTIME-VALIDATION-GUIDE.md)
- [OPENAI-PROVIDER.md](OPENAI-PROVIDER.md)
- Scripts: `scripts/content-studio-validation/Start-ContentStudioPilotHost.sh` / `.ps1`
