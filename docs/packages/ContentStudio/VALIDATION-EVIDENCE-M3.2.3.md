# Validation evidence — M3.2.3 OpenAI provider (`0.1.0`)

Branch: `feature/content-studio-ai-openai`  
Base: `feature/ai-content-automation` @ `fa163cf1` (#393)  
Gate: **OD-03 Accepted** (2026-12-04 owner M3.2.3 brief)

## Package graph

```
UMBFY.Umbraco.ContentStudio (0.3.4)
  -> AI.Abstractions (0.2.0 / contract 1.1)

UMBFY.Umbraco.ContentStudio.AI.OpenAI (0.1.0)
  -> AI.Abstractions (0.2.0)
  -> Umbraco.Cms.Core (registration)
  -> Microsoft.Extensions.Http (IHttpClientFactory → AiEgress)

Core does NOT reference OpenAI.
```

## Automated results

| Check | Result |
| --- | --- |
| OpenAI fake-HTTP tests (U18) | **PASS** 15/15 |
| OpenAI fake-HTTP tests (U17) | **PASS** 15/15 |
| ContentStudio.Tests (U18) | **PASS** 318/318 |
| ContentStudio.Tests (U17 channel) | **PASS** 318/318 |
| ContentStudio.Umbraco17.Tests | **PASS** 3/3 |
| Architecture.Tests | **PASS** 68/68 (incl. OpenAI boundary rules) |
| Client lint / check / vitest | **PASS** (45 tests) |
| `dotnet pack` OpenAI 0.1.0 | **PASS** → `artifacts/packages/ContentStudio.AI.OpenAI/` |

## Pack inspection (OpenAI)

- Package id `UMBFY.Umbraco.ContentStudio.AI.OpenAI`, version `0.1.0`
- Contains provider DLL + README/CHANGELOG/LICENSE only (no credentials, no core assemblies)
- Depends on AI.Abstractions (not Content Studio core)

## Not run in this PR (owner / host)

- Live disposable Umbraco 17/18 host install/remove matrix with signed-in backoffice screenshots
- Manual smoke with a customer-owned OpenAI API key (documented in [OPENAI-PROVIDER.md](OPENAI-PROVIDER.md))
- Full `scripts/verify.sh` / `scripts/verify.ps1` (Content Studio + OpenAI + architecture covered above; Starter Kit unrelated)

## Security notes

- Connection test uses `GET /v1/models` only (no inference / no authored content)
- Generation adapters exercised only against deterministic fake HTTP
- Official host `api.openai.com` enforced; egress named client `UMBFY.ContentStudio.AiEgress`
- No OAuth / ChatGPT login advertised
