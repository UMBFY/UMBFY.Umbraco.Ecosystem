# Content Studio — OpenAI provider (M3.2.3 + PR A validation)

Package: `UMBFY.Umbraco.ContentStudio.AI.OpenAI` **0.1.1**  
Provider id: `umbfy.contentstudio.ai.openai`  
Gate: **OD-03 Accepted** (2026-12-04). OpenAI E2E prioritization defers Gemini/Ollama until this path is validated.

## Compatibility

| Package | Version |
| --- | --- |
| Content Studio core | ≥ 0.3.27 (strict structured-output hotfix) |
| AI.Abstractions | ≥ 0.3.1 (contract **1.2**; `AiProviderException`) |
| Umbraco | `[17.0.0, 19.0.0)` |

Core does **not** reference this package. Install both NuGets on the host (or ProjectReference OpenAI only on disposable validation hosts).

## Official API surface

- Base URL: `https://api.openai.com/` only (compatible gateways are a separate future package).
- Auth: Bearer API key from core-resolved `AiResolvedConnection` / `AiApiKeyCredential`.
- Connection test & model list: `GET /v1/models` (no inference).
- Text & structured generation: `POST /v1/responses` with optional `text.format` `json_schema` (strict).
- Cost estimation: unavailable in-package (no maintained pricing source).

## Security

- Credentials stored only by Content Studio core (Data Protection).
- Outbound HTTP via named client `UMBFY.ContentStudio.AiEgress` (allowlist, HTTPS, SSRF, redirects, size, consent).
- `api.openai.com` is allowed by installing the package (ADR-0030). The operator must attest the durable key ring (see [DATA-PROTECTION-RUNBOOK.md](DATA-PROTECTION-RUNBOOK.md)).
- Errors scrubbed; secrets never in descriptors, logs or `ToString`.

## Automated fixtures (PR A)

Kit-independent synthetic site under
`src/Extensions/ContentStudio/tests/UMBFY.Umbraco.ContentStudio.Tests/Fixtures/RepresentativeWebsite/`:

- Homepage, service listing/detail, blog article, contact, element card
- Multilingual EN/DA values
- Rich text, SEO, Block Grid, unsupported editors, unmapped properties
- Semantic mapping export for generation-ready roles (canonical URL explicitly `None`)

Content Studio must remain independent of Starter Kit. A separate owner-controlled Starter Kit host may be used for
contrast; production `v18.umbfy.com` must never be mutated by automated tests.

## Manual owner smoke (customer-owned key)

**Requires:** explicit owner permission, a customer-owned OpenAI API key, and a bounded usage budget. Never pull keys
from unrelated apps or developer credentials without authorisation. Never paste keys into issues, PRs, fixtures or logs.

### Disposable host matrix (Umbraco 17 and 18)

1. Pack independently: Content Studio **0.3.27**, AI.Abstractions **0.3.1**, AI.OpenAI **0.1.1** → local feed or folder.
2. Fresh disposable host **without** Starter Kit; install core + Abstractions + OpenAI nupkgs (not project references alone).
3. Configure:
   - No outbound host entry is needed for `api.openai.com`
   - Durable Data Protection key ring + `UMBFY:ContentStudio:Ai:DurableKeyRingAttested: true`
4. Start the host; confirm package migrations and Content Studio registration.
5. Content Studio → AI connectors: OpenAI appears; create connection (API key write-only); endpoint `https://api.openai.com/`.
6. Test connection; list models (expect `GET /v1/models` only — no authored content).
7. Restart host; confirm connection still Available and credential decrypts.
8. Uninstall OpenAI package → saved connection shows missing-provider; reinstall → rediscovery + test succeeds.
9. Restricted user without site Browse: site-scoped connection hidden.
10. Optional second host **with** Starter Kit imported for contrast; Content Studio behaviour must not require kit aliases.
11. Zero-provider host (core only): empty provider list; inventory/health still work.

### Real connectivity (optional, owner-run)

Only after steps 1–7: run Test connection and model discovery with the authorised customer key. Do **not** enable
transmission consent or send authored content until M3.3+ orchestration decisions are Accepted.

CI uses fake HTTP only — never production keys.
