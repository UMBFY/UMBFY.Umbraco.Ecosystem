# M3.2.2 architecture gate report

> M3.2.2A (AI Abstractions 0.2.0 authentication contracts, discovery filtering) was prepared on
> `task/content-studio-m3-2-2-ai-connections`. **M3.2.2B** (secure connection management) is implemented on
> `task/content-studio-m3-2-2-complete-connections-3f00` after the owner acceptances below. Owner: `harikrishna43`.

## Owner acceptances

| Item | Status |
| --- | --- |
| Customer-owned AI provider API keys (BYOK) | Confirmed / OD-14 distribution |
| Independently installable AI provider packages | **OD-14 Accepted** (2026-12-03) |
| **OD-01** ADR-0018 + ADR-0019 | **Accepted** — 2026-12-04, owner M3.2.2B task brief |
| **OD-04** Credential storage (Data Protection, core-owned) | **Accepted** — 2026-12-04 |
| **OD-05** Transmission consent | **Accepted** — 2026-12-04; policy `content-studio-transmission-consent-v1` |
| **OD-08** Permissions (M3.2.2 portion) | **Accepted** — 2026-12-04 |
| **OD-06** Persistence (connection tables only) | **Accepted** — 2026-12-04 |
| **OD-07** Retention (connection audit only) | **Accepted** — 2026-12-04; 12 months |
| ADR-0020 credential/egress design | **Accepted** — 2026-12-04 |
| Official account-based / keyless auth where permitted | Product direction confirmed; **implementation still gated** (reserved modes only) |
| OD-02, OD-11, OD-12 | **Still Proposed** |
| OD-06 / OD-07 / OD-08 (full job/proposal scopes), OD-09, OD-10, OD-13 | **Accepted** 2026-12-04 — owner M3 generation architecture approval (see [ARCHITECTURE-APPROVAL.md](ARCHITECTURE-APPROVAL.md)); M3.2.2B implemented only the connection portions |
| OD-03 | **Accepted** 2026-12-04 (M3.2.3); OpenAI `0.1.0` shipped (#394); Gemini/Ollama deferred for OpenAI E2E |

## Implemented in M3.2.2A

- Extensible authentication contracts on `UMBFY.Umbraco.ContentStudio.AI.Abstractions` **0.2.0** (contract 1.1): typed
  credential materials, reserved OAuth/enterprise modes, redacted `ToString`.
- Discovery API filters authentication modes to `AiImplementedAuthenticationModes`.

## Implemented in M3.2.2B (Content Studio 0.3.4)

1. Migration step `content-studio-ai-connections-v1` (additive; the semantic mapping step and the plan's state key are
   unchanged): `umbfyContentStudioAiConnection`, `umbfyContentStudioAiCredential`, `umbfyContentStudioAiConsent`,
   `umbfyContentStudioAiConnectionAudit`, `umbfyContentStudioAiKeyRingCanary`. Unique keys use sentinels
   (`Guid.Empty` for installation-wide, an `activeSlot` column for "one active consent"), never nullable columns.
   Mutable rows carry a revision for optimistic concurrency.
2. Data Protection credential protector (purpose `UMBFY.Umbraco.ContentStudio.ProviderCredential.v1`, sub-purpose per
   credential id), key-ring canary and health service. Credential operations fail closed unless the operator sets
   `UMBFY:ContentStudio:Ai:DurableKeyRingAttested` **and** the canary decrypts.
3. Connection service: create/update/enable/disable/delete, write-only credential replace/delete, provider-immutable
   connections, declared-settings validation, sanitized test and model discovery, missing-provider state with no
   fallback, unreadable-credential state, connection audit.
4. Consent service: policy text, grant/revoke, automatic invalidation on provider identity, site scope, credential and
   policy-version changes. Recording consent sends nothing.
5. Egress: deployment allowlist (`UMBFY:ContentStudio:Ai:AllowedOutboundHosts`), HTTPS only (HTTP for loopback only
   with `AllowLocalOllamaEndpoints`), metadata/link-local always blocked, private networks behind
   `AllowPrivateNetworkEndpoints`, connect-time DNS-rebinding check, no proxy, same-host redirects with credential
   headers stripped, bounded responses. Named client `UMBFY.ContentStudio.AiEgress`.
6. Policies `ManageProviders`, `ManageConnections`, `ManageCredentials`, `ManageConsent`, `TestConnections`,
   `ViewConnectionAudit` (Settings-section access), plus native Browse on any site root a request names.
7. Management APIs: `ai/connections` (CRUD, `credential`, `test`, `models`, `key-ring`), `ai/consent`,
   `ai/connections/audit`.
8. Semantic mapping hardening: site Browse checks on every mapping/guidance write, import and site-filtered read;
   `ApplyImportAsync` writes all accepted rows in one transaction.

Validation: [VALIDATION-EVIDENCE-M3.2.2B.md](VALIDATION-EVIDENCE-M3.2.2B.md).

## Also implemented in M3.2.2B (Settings UI)

9. Native Lit/UUI Settings dashboard: installed providers, connection list, add/edit connection sidebar modals,
   write-only secret entry, credential replace/delete, enable/disable/delete confirmations (`UMB_CONFIRM_MODAL`),
   test connection and model discovery when the provider declares those capabilities, transmission consent modal,
   key-ring health banner, empty/error/permission-denied states. No forms for uninstalled providers.

## Still BLOCKED (not implemented)

1. Gemini / Ollama / other provider packages (deferred until OpenAI E2E; OpenAI shipped in #394).
2. Any transmission of authored website content (no generation path exists; `ContentTransmission` resolution is gated
   by consent but has no caller). Jobs/proposals OD-06/07/08/13 are now Accepted — M3.3 implements durable jobs with
   fake executors only; authored-content transmission remains blocked until M3.4+ and site consent — see
   [DELIVERY-PLAN.md](DELIVERY-PLAN.md).
3. A typed egress gateway on AI.Abstractions (would need contract 1.2). Provider packages use the named
   `HttpClient` through `IHttpClientFactory` until then.
4. Deployment-supplied secret references (OD-04 later mode).
5. Signed-in disposable host screenshots for OpenAI Settings UI (owner smoke; see [OPENAI-PROVIDER.md](OPENAI-PROVIDER.md)).
