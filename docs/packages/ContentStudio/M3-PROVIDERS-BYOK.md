# ContentStudio M3: provider adapters and BYOK (proposed)

> **Status: Proposed, owner-gated** (except packaging/BYOK distribution facts in OD-14 / ADR-0027). Design only.
> [ADR-0018](../../architecture/adr/0018-content-generation-schema-driven-byok.md) is still **Proposed**. No adapter,
> credential store, endpoint or setting is implemented by this document. Modular package layout:
> [M3-AI-PROVIDERS.md](M3-AI-PROVIDERS.md) and [ADR-0027](../../architecture/adr/0027-content-studio-modular-ai-providers.md).
> First-wave provider **packages** (proposed): OpenAI, Gemini, Ollama (OD-03). Credential storage is OD-04;
> transmission consent is OD-05. Part of the [M3 architecture](M3-ARCHITECTURE.md).

## 1. Posture

ADR-0018 and ADR-0027 fix things that this design must not erode:

1. **The customer brings the model account and API keys.** UMBFY does not supply, resell or proxy inference. There is
   no mandatory UMBFY server in the request path.
2. **Credentials never leave the customer's installation in readable form.** They are protected with ASP.NET Core Data
   Protection in **Content Studio core** and are never logged, rendered or returned by a backoffice API. Provider
   packages do not own credential databases.
3. **Providers are interchangeable behind a family abstraction** (`ContentStudio.AI.Abstractions`). Vendor types do not
   leak into the engine. Implementations ship as **optional NuGet packages** discovered via DI registration.

Two further rules follow from the risk profile of sending site content to a third party:

- **Fail closed.** Absence of any safety precondition means no outbound call, never a degraded unsafe call.
- **No silent failover.** A request is only ever sent to the provider the administrator configured and consented to
  for that content. Retrying on a different provider is a new transmission.

## 2. Provider-independent contract

The contract lives in **`UMBFY.Umbraco.ContentStudio.AI.Abstractions`** (Content Studio family contract — **not** Shared).
It is illustrative until M3.2.1 is authorised. Capability-specific interfaces are preferred; see
[M3-AI-PROVIDERS.md](M3-AI-PROVIDERS.md) §4.

```csharp
// Illustrative only. Not implemented. Names are placeholders.
public interface IAiStructuredGenerator  // in AI.Abstractions
{
    string ProviderId { get; }
    Task<StructuredGenerationResult> GenerateStructuredAsync(
        ResolvedProviderConnection connection, StructuredGenerationRequest request, CancellationToken ct);
}
```

`ResolvedProviderConnection` is built **by the core egress gate** (section 7), contains the decrypted credential only
in memory for the duration of the call, and is never serialised. Provider packages do not read credential storage.

### 2.1 Capabilities

Each adapter declares what it supports, and the engine adapts rather than assuming parity:

| Capability | Meaning | Notes |
| --- | --- | --- |
| Text generation | Free-text completion | Baseline for every adapter |
| Structured output | `Native` (provider enforces a JSON Schema), `ToolEmulated` (schema carried as a forced tool/function), or `PromptOnly` (schema in the instructions) | The mechanism differs by provider and by server version among "compatible" servers; it must be **probed or declared per connection**, not assumed. Package-side validation is authoritative in all three cases |
| Model selection | Administrator picks a model id from a list or enters one | Model ids are customer configuration, stored as opaque strings. The package ships no model-name allowlist and makes no claim about model quality |
| Model listing | Provider can enumerate models | Optional; manual entry is always available |
| Free or paid | A label on each listed model | Comes from the prices that the service reports, or from a fact about the whole service. "Unknown" is shown as such. The package ships no price list, because it would soon be wrong |
| Health | Cheap credential-and-endpoint check | Must not send site content |
| Usage reporting | Provider returns token counts | If absent, usage is estimated and **labelled** as estimated |
| Cost | Price per token | Not reported by providers uniformly; optional customer-entered price table. Cost is always an **estimate**, never a bill |
| Cancel | Caller cancellation | Guaranteed client-side (the HTTP call is aborted). Provider-side cancellation and billing stop are **not** assumed |
| Context limit | Maximum input/output tokens | Declared or customer-entered; used for pre-flight sizing |

Streaming is not required for M3 (non-streaming only); it can be added later without changing the contract's
outcome shape.

### 2.2 Request and result shape (sketch)

```text
StructuredGenerationRequest {
  correlationId, idempotencyKey,
  modelId,
  instructions,            // package-owned, versioned template + customer brand voice
  untrustedSegments[],     // labelled data: brief, existing values; never instructions
  jsonSchema,              // derived from the capability profile
  limits { maxOutputTokens, timeout },
  sampling? { temperature? }  // only if the adapter supports it; otherwise ignored
}

StructuredGenerationResult {
  outputJson,              // raw; still untrusted
  modelUsed, providerRequestId?,
  usage { inputTokens?, outputTokens?, estimated: bool },
  finishReason,            // normalised: Completed | Truncated | ContentFiltered | Other
  latency
}
```

The result is **never** parsed into content directly. It passes to the validator (see
[M3-ARCHITECTURE.md](M3-ARCHITECTURE.md) section 4.2).

### 2.3 Error normalisation

Adapters map provider-specific failures to a closed set, so retry, UI and diagnostics logic is provider-independent:

| Kind | Typical cause | Retry? |
| --- | --- | --- |
| `Authentication` / `Authorization` | Bad, revoked or under-scoped key | No; provider marked needs-attention |
| `RateLimited` | HTTP 429 or equivalent | Yes, honouring `Retry-After` when present |
| `QuotaExceeded` | Account budget exhausted | No |
| `ModelNotFound` | Unknown or retired model id | No |
| `InvalidRequest` | Rejected parameters or schema unsupported by this server | No (may trigger a downgrade of structured-output mode if allowed) |
| `ContextLengthExceeded` | Input too large | No; reduce context |
| `ContentFiltered` | Provider policy blocked the request or output | No |
| `Timeout` | No response within limit | Yes (bounded) |
| `Unavailable` / `Network` | 5xx, connection reset, DNS | Yes (bounded) |
| `MalformedResponse` | Not parseable as the expected envelope | Yes once, then fail |
| `Cancelled` | Caller cancelled | No |
| `BlockedByPolicy` | Raised by **our** egress gate (consent, allowlist, SSRF) | No; never reached the provider |
| `Unknown` | Anything else | No |

Each normalised error carries `Retryable`, optional `RetryAfter`, and the provider's own message.

**Verbatim vs safe.** ADR-0018 requires provider errors to be surfaced rather than flattened, because support
questions about keys, quotas and bills arrive anyway. A raw provider message can also echo request content or key
fragments. The proposed rule: store and display the provider message **after** secret scrubbing (known key patterns
and the configured credential value) and a length cap, show it only to users with provider-management or job-history
permission, and never include request bodies in errors, logs or diagnostics. This balances the ADR's intent with the
leak risk and is flagged in OD-01 as an interpretation to confirm.

### 2.4 Timeouts, retries, rate limits

Proposed defaults (all configurable within owner-approved bounds):

| Control | Proposed default | Notes |
| --- | --- | --- |
| Per-request timeout | 60 s | Hard upper bound set by deployment configuration |
| Job deadline | 5 min | After this the job is `Failed(Timeout)` |
| Transient retries (`RateLimited`, `Unavailable`, `Timeout`) | up to 2, exponential backoff with jitter | Separate budget from validation retries |
| Validation retries (output rejected) | up to 2 | Counted per job, each is a billable call, shown in usage |
| Client rate limit | Per provider connection, token bucket, per node | Smooths bursts; approximate on multi-node |
| Hard usage caps | Enforced from the database usage ledger (per site / user / day) | Authoritative on multi-node; see the jobs doc |

Retries obey the cancellation request and the job deadline. A retry never changes the destination host.

## 3. Proposed targets

These describe intent and likely mechanisms; **exact request formats are confirmed during the adapter work (M3.2) and
this table is not a specification of any third party's API.**

| Target | What it covers | Notes and risks |
| --- | --- | --- |
| **OpenAI-compatible** | The widely implemented chat-completions style HTTP API, including hosted and self-hosted servers that mimic it | "Compatible" is not "identical": structured-output support, auth header names and error shapes vary. The adapter must treat structured-output mode as a per-connection capability and degrade to `PromptOnly` with strict package validation. Some hosted variants need a different URL or auth shape and may need a dedicated adapter rather than configuration |
| **Anthropic** | The provider's messages API | Likely uses forced tool-use with an input schema to obtain structured output. Separate adapter; separate error mapping |
| **Ollama** | A self-hosted local model server | Strong fit for the "content never leaves our tenant" buyers named in ADR-0018. Endpoint is typically loopback or a private network address, which the SSRF guard blocks by default (section 5). Capability depends on the installed model and server version; model quality varies widely and must be evaluated by the customer |

The package ships **no vendor SDK dependency** by default: plain `HttpClient` against documented HTTP APIs keeps the
dependency surface, supply-chain exposure and licensing footprint small and avoids a vendor type reaching the engine.

Testing approach: contract tests run each adapter against an in-process fake HTTP server that reproduces success,
rate limit, auth failure, malformed envelope, oversized body, slow response and mid-stream disconnect. **No CI test
uses a real key or a real third party.** Live smoke tests are manual, owner-run, with a customer-owned key that is not
persisted in the repository or logs.

Recommended initial set (OD-03): a minimum of **two** structurally different adapters so the abstraction is actually
exercised. Proposed: OpenAI-compatible (broadest reach) and Ollama (self-hosted story), with Anthropic as a follow-up
once the contract has survived the first two. The owner decides.

## 4. BYOK credential handling

### 4.1 Storage and protection

Credentials are stored in a package-owned table (separate from provider settings so that listing or exporting
settings can never touch ciphertext) as the output of `IDataProtector.Protect`:

- Purpose string like `UMBFY.Umbraco.ContentStudio.ProviderCredential.v1`, with a **per-credential sub-purpose** (the
  credential's id), so ciphertext cannot be copied between rows or reused for another purpose.
- The plaintext exists only in memory, in the egress gate, for one outbound call. It is not cached for longer than a
  call, not placed in `IOptions`, and not included in exceptions, logs or diagnostics.
- The credential row records metadata only: id, provider id, created/rotated times and principals, key-ring
  fingerprint at protection time. No reversible derivative of the secret (no last-four by default; OD-04).

Alternative modes (OD-04) include a **deployment-supplied secret** (environment variable or secret-store reference
resolved at runtime, never persisted by the package). It is operationally the strongest posture and is attractive for
enterprise buyers. It adds scope but also **removes** the Data Protection dependency for that provider. It is
recommended as a later addition, not part of the first slice.

### 4.2 The durable key ring (production gate)

Data Protection encrypts with a key ring. ADR-0018 already records the failure mode: on hosting that defaults to an
ephemeral key ring, a credential is lost on recycle. Multi-node adds a second one: nodes must **share** the key ring
and agree on the application name (the discriminator that scopes protected payloads), otherwise a credential saved on
one node cannot be read by another.

Requirements for production use:

- Keys persisted to a shared, durable location (for example a shared database table, blob storage with an
  encryption-at-rest protector, or a shared file system) and **the same application discriminator on every node**.
- Detection is necessarily imperfect (the framework does not expose "is this ring durable"). The proposed layered
  check:
  1. **Canary round-trip.** At setup, protect a canary and store its ciphertext. On start-up and in a periodic
     health check, unprotect it. Failure means credentials are **unreadable** on this node.
  2. **Configuration inspection** for known non-durable repository types and defaults, producing warnings.
  3. **Operator attestation.** A deployment-config setting (default: attestation required) in which the operator
     asserts the ring is durable and shared. Without it, credential entry is refused.
- **Fail-closed behaviour:** if the canary fails or attestation is missing, the package **will not accept a new
  credential and will not use a stored one**. Providers show `Unavailable: credential cannot be read` rather than
  failing at job time. M0–M2 features are unaffected.
- The setup experience states the reason in plain terms ("the Data Protection key ring is not shared across servers")
  and links to the runbook; it does not leave the administrator to discover it from a failed job.

### 4.3 Lifecycle

| Operation | Behaviour |
| --- | --- |
| **Create** | Secret submitted once, in a request body over HTTPS only (never a query string). Validated by a health check **before** it is committed. The response contains status only |
| **Replace (rotate)** | New secret validated by a health check, then swapped atomically; old ciphertext deleted; audit event (who, when, provider). In-flight calls finish with whichever secret they already resolved |
| **Delete** | Ciphertext removed, provider disabled; queued/running jobs for that provider fail with `CredentialRemoved`; audit event. Proposals already produced are unaffected |
| **Data Protection key rotation** | Handled by the framework (old keys stay available for decryption); no re-encryption needed. If an operator deletes old keys, affected credentials become unreadable and the canary detects it |
| **Backup/export** | Settings export **never** includes credentials. A restored database in an environment with a different key ring yields `Unavailable`, not a crash |

### 4.4 Masked status and the "no credential-returning API" rule

There is **no endpoint, model, log line, diagnostic snapshot, export or exception message that returns, echoes or
derives a credential.** The provider status resource exposes only:

- `credentialState`: `NotConfigured`, `Configured`, `Unreadable`, `Removed`;
- `updatedUtc`, `updatedBy` (principal key and display name);
- `health`: last health result, time, and normalised error kind;
- endpoint host and model id (non-secret configuration), with any URL userinfo rejected at entry.

Specific hazards to test for, in addition to the obvious:

- model binding and validation errors must not echo the submitted secret in problem details;
- request-body logging and exception telemetry must exclude the secret field;
- the secret field is write-only in the generated OpenAPI client and UI (no read-back model exists to leak);
- edit forms never prefill; "Replace key" is the only path;
- crash dumps and memory residency are accepted risks outside scope; the plaintext lifetime is minimised to limit it.

## 5. Egress control and SSRF

The provider endpoint is administrator-supplied input that the server will connect to, which is the textbook SSRF
shape. Controls, in layers:

1. **Deployment allowlist (fail-closed).** A deployment-configuration list of permitted hosts (or host patterns). It
   is **not** editable from the backoffice, so a compromised or careless backoffice administrator cannot redirect
   traffic. A provider's configured endpoint must match an
   entry, or be the fixed host that an installed provider package declares (ADR-0030; HTTPS and port 443 only, can be
   turned off). **With an empty list and no such package there are no outbound provider calls.**
2. **Scheme and shape.** HTTPS only. Loopback/private-network exceptions (needed for Ollama) are separate, explicit
   allowlist entries marked as private. Userinfo in the URL is rejected. Only configured ports are allowed. The
   request path is fixed by the adapter; only the base URL is configurable.
3. **Resolved-address check at connect time.** DNS is resolved by the connection layer and the **resolved IP** is
   validated, not just the hostname, blocking loopback, link-local (including the cloud instance metadata address),
   RFC 1918 private ranges, unique-local and unspecified addresses, and IPv4-mapped IPv6 forms, unless the entry is an
   explicit private allowlist match. Validating at connect time (rather than before) defeats DNS rebinding.
4. **No automatic redirects.** A redirect is a failure (`BlockedByPolicy`), or at most revalidated through the same
   gate; it never follows to an unvetted host.
5. **Bounded I/O.** Maximum response size, content-type check, and hard timeouts so a hostile or broken endpoint cannot
   exhaust memory or workers.
6. **One outbound path.** All adapters use a single named `HttpClient` pipeline that applies layers 1–5; an adapter
   cannot construct its own client.
7. **No credentials in URLs; no credential forwarding.** The credential is attached by the gate to the headers the
   adapter declares and to nothing else, and is stripped on any redirect.

Tests (ADR-0018 "Enforced by", QA plan): endpoint pointing at metadata address, loopback, a hostname resolving to a
private address, a redirect to an internal host, an IPv6 literal, and an oversized body all fail closed.

## 6. Consent for external transmission

Sending page content to a third party is a decision the customer organisation must make knowingly. The package cannot
decide it, and it must not infer consent from the existence of an API key.

Proposed model (OD-05):

- A **transmission policy** per provider connection (and per site where an installation hosts several), recorded by a
  permitted administrator:
  - which data categories may be sent: mapped text fields of the selected document, brief text, brand-voice text,
    existing alt text/filenames; **never** editor identity, credentials or user lists;
  - document types or subtrees excluded from transmission ("never send"), enforced by the context assembler;
  - an acknowledgement that selected content will be sent to the named host, who recorded it, when, and the **policy
    text version** shown.
- Consent is **invalidated** by a change to the endpoint host, provider kind, or policy text version, and by removal
  of the credential. A new consent is required before the next call.
- Every run shows, in the pre-flight confirmation, the destination host, the categories and the **count** of items
  to be sent. The user sees what is about to leave the system.
- The package does not claim to detect personal data in content. It can warn that content may contain personal data
  and rely on the exclusion rules; it does not promise anonymisation.
- Absence of consent is `BlockedByPolicy`; jobs cannot be queued for a provider without it.

### 6.1 Legal wording

This design is intended so that **UMBFY does not itself receive or process the customer's content**: the call goes
from the customer's installation to a provider the customer chose under the customer's own agreement. How the parties
are characterised in law (controller, processor, sub-processor, international transfer mechanism) depends on the
customer's arrangements and facts and is for the customer and its advisers. This document makes no absolute legal
claim about UMBFY's role. ADR-0018 states the conclusion more firmly ("UMBFY is therefore not a processor"); the owner
should have the wording reviewed before it appears in marketing, the licence terms or the in-product consent text
(OD-01, OD-05). Consent text, retention periods and regional commitments are product and legal gates, not something the
code can assert.

## 7. The egress gate (sequence)

```mermaid
sequenceDiagram
  participant W as Worker
  participant G as Egress gate
  participant C as Credential store
  participant P as Provider adapter
  participant X as Provider endpoint
  W->>G: request (provider id, assembled context)
  G->>G: licence capability, consent valid, exclusions, limits
  G->>G: key ring healthy, endpoint matches deployment allowlist
  G->>C: decrypt credential (in memory)
  C-->>G: secret
  G->>P: resolved connection + request
  P->>X: HTTPS call (resolved IP validated at connect)
  X-->>P: response
  P-->>G: normalised result or normalised error
  G-->>W: result + usage (secret already discarded)
```

Any failed precondition returns `BlockedByPolicy` before the credential is decrypted.

## 8. Permissions (summary)

| Action | Proposed policy |
| --- | --- |
| See provider status (masked) | Provider-view policy (administrators) |
| Create, replace, delete credential; edit provider; run health check | **Manage providers** (administrators only) |
| Record or revoke transmission consent | **Manage providers** (or a distinct "manage consent" permission if the owner wants separation of duties) |
| Run generation | Generate policy + native node permission; **no ability to see or change credentials** |

Detail and the Umbraco permission mechanism are OD-08.

## 9. Scope boundaries

- No implementation, migrations or UI in this PR.
- No automatic provider selection, ranking or failover.
- No UMBFY-hosted proxy, key escrow or shared key.
- No fine-tuning, embeddings or retrieval over site content in M3.
- No claim about the quality, safety, price or data handling of any provider.

## 10. Open questions for the owner

1. Initial adapters: which two (OD-03)?
2. Credential storage: Data Protection only, or also deployment-supplied secrets (OD-04)?
3. Is operator attestation of a durable key ring acceptable as a hard gate, given detection is heuristic?
4. Transmission policy scope: per provider, per site, or both (OD-05)?
5. Is verbatim-after-scrubbing the intended reading of ADR-0018's "surface provider errors verbatim" (OD-01)?
