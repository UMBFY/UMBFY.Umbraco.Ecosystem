# Changelog

## Unreleased

- Package boundary + authentication-mode smoke tests for OpenAI E2E PR A validation (no behaviour change).

## 0.1.0

- Initial independently installable OpenAI provider (`umbfy.contentstudio.ai.openai`).
- Registers via Umbraco composer against AI.Abstractions; uses Content Studio core connections + AiEgress.
- Implements connection testing (`GET /v1/models`), model listing, Responses API text + structured (`json_schema`) generation.
- Official `api.openai.com` host only; no compatible-gateway endpoints; no OAuth/ChatGPT login; no credential storage.
