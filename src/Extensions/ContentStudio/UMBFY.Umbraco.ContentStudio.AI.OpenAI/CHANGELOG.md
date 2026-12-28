# Changelog

## Unreleased

- Models are labelled as paid, and models for pictures, speech, search and other work are told apart from text models.
- `api.openai.com` works without an `AllowedOutboundHosts` entry.
- An account without credit gives `QuotaExceeded` at once, without retries.
- A structured answer cut off at the output limit is now retryable instead of failing the job.
- Makes pictures when an image model is entered on the connection. Empty by default.

## 0.1.1

- Depends on `UMBFY.Umbraco.ContentStudio.AI.Abstractions` **0.3.1** (`AiProviderException`).
- OpenAI strict `json_schema` keyword preflight; map schema HTTP 400 to non-retryable
  `Configuration` / `AiProviderException` (no identical-schema retry loops).
- Provider contract version remains **1.2**.

## 0.1.0

- Initial independently installable OpenAI provider (`umbfy.contentstudio.ai.openai`).
- Registers via Umbraco composer against AI.Abstractions; uses Content Studio core connections + AiEgress.
- Implements connection testing (`GET /v1/models`), model listing, Responses API text + structured (`json_schema`) generation.
- Official `api.openai.com` host only; no compatible-gateway endpoints; no OAuth/ChatGPT login; no credential storage.
