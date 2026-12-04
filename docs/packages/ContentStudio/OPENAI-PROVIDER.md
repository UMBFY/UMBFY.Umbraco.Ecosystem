# Content Studio — OpenAI provider (M3.2.3)

Package: `UMBFY.Umbraco.ContentStudio.AI.OpenAI` **0.1.0**  
Provider id: `umbfy.contentstudio.ai.openai`  
Gate: **OD-03 Accepted** (2026-12-04 owner M3.2.3 brief)

## Compatibility

| Package | Version |
| --- | --- |
| Content Studio core | ≥ 0.3.4 |
| AI.Abstractions | ≥ 0.2.0 (contract **1.1**) |
| Umbraco | `[17.0.0, 19.0.0)` |

Core does **not** reference this package. Install both NuGets on the host.

## Official API surface

- Base URL: `https://api.openai.com/` only (compatible gateways are a separate future package).
- Auth: Bearer API key from core-resolved `AiResolvedConnection` / `AiApiKeyCredential`.
- Connection test & model list: `GET /v1/models` (no inference).
- Text & structured generation: `POST /v1/responses` with optional `text.format` `json_schema` (strict).
- Cost estimation: unavailable in-package (no maintained pricing source).

## Security

- Credentials stored only by Content Studio core (Data Protection).
- Outbound HTTP via named client `UMBFY.ContentStudio.AiEgress` (allowlist, HTTPS, SSRF, redirects, size, consent).
- Operator must allowlist `api.openai.com` and attest the durable key ring (see [DATA-PROTECTION-RUNBOOK.md](DATA-PROTECTION-RUNBOOK.md)).
- Errors scrubbed; secrets never in descriptors, logs or `ToString`.

## Manual owner smoke (customer-owned key)

1. Host with Content Studio 0.3.4+ and this package; restart.
2. Configure `AllowedOutboundHosts: ["api.openai.com"]` and key-ring attestation.
3. Settings → Content Studio AI → create OpenAI connection (API key); endpoint `https://api.openai.com/`.
4. Test connection; list models.
5. Uninstall package → missing-provider state for saved connection; reinstall → rediscovery.
6. Do **not** enable transmission consent or send authored content until M3.3+ orchestration is Accepted.

CI uses fake HTTP only — never production keys.
