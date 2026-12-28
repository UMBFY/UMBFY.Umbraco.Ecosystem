# ADR-0027: Content Studio AI providers are independently installable packages

- **Status:** Accepted — distribution model 2026-12-03 (OD-14); credential, consent and egress design 2026-12-04
  (owner M3.2.2B task brief, matching OD-14 + OD-04/OD-05). The first-wave provider set (OD-03) is **not** accepted.
- **Date:** 2026-12-03
- **Scope:** Content Studio product family (core + AI abstraction + AI provider packages)
- **Amends / complements:** [ADR-0018](0018-content-generation-schema-driven-byok.md),
  [ADR-0026](0026-content-studio-m3-architecture-amendments.md); reconciles with
  [ADR-0002](0002-dependency-boundaries.md)
- **Product detail:** [M3-AI-PROVIDERS.md](../../packages/ContentStudio/M3-AI-PROVIDERS.md),
  [OWNER-DECISIONS.md](../../packages/ContentStudio/OWNER-DECISIONS.md) OD-14 / OD-03

## Context

ADR-0018 requires customer-owned credentials (BYOK) and provider adapters that do not leak vendor types into the
generation engine. Readiness docs initially described adapters as **internal** to the single Content Studio package.

The owner has **confirmed** two distribution requirements:

1. AI providers use **customer-owned API keys** (BYOK remains mandatory).
2. Provider implementations are distributed as **independently installable NuGet packages**. Customers install only
   the providers they need. Content Studio must **discover** installed providers and surface their configuration in
   the backoffice. Content intelligence and SEO assessment must keep working with **zero** provider packages installed.

Bundling every adapter inside `UMBFY.Umbraco.ContentStudio` would force every customer to take every vendor dependency
surface, contradict independent install, and muddy ADR-0002's "no sibling extension references" rule if adapters lived
as peer packages without an explicit family contract.

This ADR defines a **Content Studio AI product family** so modular providers stay compatible with ADR-0002 **without**
adding a general-purpose Shared contract and **without** an ad-hoc dependency exception.

## Decision

### 1. Package naming and roles

| Package | Role |
| --- | --- |
| `UMBFY.Umbraco.ContentStudio` | Core: intelligence, health/SEO, (later) mappings, jobs, proposals, **credential store**, registry, Settings UI |
| `UMBFY.Umbraco.ContentStudio.AI.Abstractions` | Lightweight **family contract**: provider identity, capabilities, portable request/response DTOs, registration markers. **Not** Shared |
| `UMBFY.Umbraco.ContentStudio.AI.<Provider>` | One NuGet per provider implementation |

Named provider packages (catalogue; **do not scaffold empty projects** until an accepted backlog item ships them):

- `…AI.OpenAI`, `…AI.Gemini`, `…AI.Ollama` — **proposed first implementation targets**
- `…AI.Anthropic`, `…AI.AzureOpenAI`, `…AI.DeepSeek`, `…AI.OpenAICompatible` — reserved names for later

### 2. Dependency direction (ADR-0002 reconciliation)

```text
ContentStudio          -> Shared, Umbraco, ContentStudio.AI.Abstractions
ContentStudio.AI.*     -> ContentStudio.AI.Abstractions (+ provider-specific HTTP/SDK deps as needed)
ContentStudio.AI.*     -/-> ContentStudio, sibling AI.* packages, Hub types, Starter Kit, Web/Core
ContentStudio          -/-> any ContentStudio.AI.<Provider>
AI.Abstractions             -/-> ContentStudio, providers, Shared (prefer zero Shared dependency), vendor SDKs
```

- **`AI.Abstractions` is a dedicated Content Studio extension contract**, not `UMBFY.Umbraco.Shared`. It exists so the
  core and provider packages share portable shapes without becoming "sibling feature packages" that reference each
  other.
- This is a **defined product-family boundary**, not an unapproved exception to ADR-0002. Architecture tests must
  encode the allow-list explicitly when packages exist (core may reference Abstractions; providers may reference
  Abstractions only among UMBFY.Umbraco.*; no provider↔provider; no core→provider).
- Discovery uses **documented DI / Umbraco composer registration**, not uncontrolled assembly scanning or dynamic
  assembly loading.

### 3. Contract ownership and evolution

- Abstractions owns stable provider ids, display metadata descriptors, auth-mode enums, capability flags, portable
  generation/structured-output/health/model-list/usage/cost DTOs, and normalised error kinds.
- Prefer **capability-specific interfaces** (e.g. text, structured, image, vision) over one mega-interface.
- Additive-only public surface on Abstractions; breaking changes require a major version. Providers declare a
  **contract version** the registry validates.
- Vendor SDK types **must not** appear on Abstractions or Content Studio public APIs.

### 4. Registration, discovery and lifecycle

- Each provider package calls a documented `AddContentStudioAiProvider…` / composer registration that adds
  `IContentStudioAiProvider` (name illustrative) into DI.
- Content Studio's registry enumerates registered providers, validates unique ids, contract version, required
  metadata, auth modes and capability declarations.
- Defective or incompatible providers are **isolated**: logged/marked unavailable; **M0–M2 read-only features
  continue**.
- Uninstall: provider assembly gone → connections for that provider id show **Missing provider** actionable state;
  credentials remain protected in core storage until deleted; **no silent failover** to another provider
  ([ADR-0031](0031-content-studio-ai-routing-and-fallback.md) allows one that an administrator chose).

### 5. Credentials, consent and authorization (centralised in core)

- **Content Studio core owns** connection records, encrypted credentials, consent, egress policy and task routing.
- Provider packages **do not** create credential databases or return secrets.
- Credential handling follows OD-04 / ADR-0026 (Data Protection, write-only APIs, fail-closed without durable key
  ring). **Accepted 2026-12-04 with OD-04:** ciphertext lives in the core table `umbfyContentStudioAiCredential`;
  credential operations require the operator attestation `UMBFY:ContentStudio:Ai:DurableKeyRingAttested` and a
  readable key-ring canary.
- Outbound provider traffic uses the core-registered named `HttpClient` `UMBFY.ContentStudio.AiEgress` (resolved via
  `IHttpClientFactory`): deployment allowlist, HTTPS only, metadata/link-local blocked, private networks and loopback
  only behind deployment flags, connect-time address validation, no proxy, same-host redirects with credential headers
  stripped, bounded responses. A typed gateway on Abstractions is deferred to a later contract minor version.
- Only the selected provider receives the decrypted secret **in memory** for an authorised operation.
- Manage-providers policy (OD-08) stays on core Management APIs.

### 6. NuGet, compatibility and release

- Core **must not** take a NuGet dependency on any concrete `AI.<Provider>` (no transitive install of providers).
- Each provider package versions independently within a documented Abstractions range (e.g. Abstractions `[1.0.0,2.0.0)`).
- Dual Umbraco channel `[17.0.0,19.0.0)` applies to all family packages (ADR-0003).
- Independent packing, README, CHANGELOG, tests and install/remove docs per shipped provider.
- Third parties may implement Abstractions and register the same way; UMBFY does not load arbitrary remote packages at
  runtime.

### 7. What this does **not** approve

- OD-02, OD-03 or OD-10…OD-13 (ADR-0018/0019 and OD-01/04/05 were accepted separately on 2026-12-04).
- Concrete provider packages, transmission of authored content, generation jobs, or content mutation.
- Adding AI contracts to Shared or coupling Marketing to Content Studio credential stores.

## Consequences

- Customers install a small core and optional AI packages; intelligence works offline without AI NuGets.
- Implementation proceeds as **separate PRs** (Abstractions + registry, connections, then each provider, then UI/routing,
  then pack/QA) — not one mega-provider PR.
- Architecture tests grow a Content Studio AI family allow-list; Hub and other extensions remain untouched.
- Marketing may later consume a **portable** copy of request/response shapes only if two consumers and Shared rules
  justify it; until then, no Shared move and no shared credential store
  ([MARKETING-INTEGRATION.md](../../packages/ContentStudio/MARKETING-INTEGRATION.md)).

## Enforced by

- Future: `DependencyBoundaryTests` Content Studio AI family facts; per-provider architecture tests; nupkg graph
  checks (core nupkg contains no provider assemblies).
- Design docs: [M3-AI-PROVIDERS.md](../../packages/ContentStudio/M3-AI-PROVIDERS.md), revised
  [M3-PROVIDERS-BYOK.md](../../packages/ContentStudio/M3-PROVIDERS-BYOK.md),
  [M3-BACKLOG.md](../../packages/ContentStudio/M3-BACKLOG.md) M3.2.1–M3.2.7.
- [ADR-0002](0002-dependency-boundaries.md), [ADR-0003](0003-umbraco-17-18-dual-channel.md),
  [ADR-0015](0015-render-path-no-external-calls.md), [ADR-0018](0018-content-generation-schema-driven-byok.md),
  [ADR-0026](0026-content-studio-m3-architecture-amendments.md).
