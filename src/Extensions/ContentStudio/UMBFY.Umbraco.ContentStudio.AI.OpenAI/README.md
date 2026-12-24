# UMBFY.Umbraco.ContentStudio.AI.OpenAI

Independently installable OpenAI provider for Content Studio (M3.2.3 / OD-03).

## Install

```bash
dotnet add package UMBFY.Umbraco.ContentStudio
dotnet add package UMBFY.Umbraco.ContentStudio.AI.OpenAI
```

Restart the site. Content Studio Settings → AI providers should list **OpenAI**.

## Requirements

- Content Studio **≥ 0.3.27** for the strict structured-output hotfix (business-aware SEO).
- AI.Abstractions **≥ 0.3.1** (contract **1.2** major-compatible; includes `AiProviderException`).
- Deployment allowlist must include `api.openai.com`:

```json
{
  "UMBFY": {
    "ContentStudio": {
      "Ai": {
        "DurableKeyRingAttested": true,
        "AllowedOutboundHosts": [ "api.openai.com" ]
      }
    }
  }
}
```

Connection endpoint: `https://api.openai.com/` (this package rejects other hosts).

## Capabilities

| Capability | Support |
| --- | --- |
| Auth | Customer API key / bearer (core-stored) |
| Connection test | `GET /v1/models` (no inference) |
| Model listing | `GET /v1/models` |
| Text generation | Official **Responses** API (`POST /v1/responses`) |
| Structured output | Responses `text.format` `json_schema` (strict) |
| Pictures | `POST /v1/images/generations`, when an image model is entered on the connection |
| Cost estimation | Unavailable (no maintained pricing source in-package) |
| OAuth / ChatGPT login | Not implemented |

## Security

- No credential database in this package; secrets stay in Content Studio core.
- Outbound HTTP uses named client `UMBFY.ContentStudio.AiEgress` only.
- Errors are scrubbed and length-capped; secrets never appear in descriptors or `ToString`.
- No authored Umbraco content is sent by this package itself — orchestration/consent remain in core.

## Manual smoke test (owner)

1. Attest Data Protection + allowlist `api.openai.com`.
2. Install packages; open Settings → Content Studio AI.
3. Create an OpenAI connection with a customer-owned key; endpoint `https://api.openai.com/`.
4. Test connection; discover models; grant transmission consent before any content-bound job (future M3.3+).

CI never uses live OpenAI keys.
