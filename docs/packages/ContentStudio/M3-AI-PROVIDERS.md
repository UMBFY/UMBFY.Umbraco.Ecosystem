# Content Studio: independently installable AI provider packages (proposed)

> **Status: Proposed architecture**, except the owner-confirmed packaging/BYOK distribution facts recorded in
> [OD-14](OWNER-DECISIONS.md) and [ADR-0027](../../architecture/adr/0027-content-studio-modular-ai-providers.md).
> No provider adapters, credential stores, Management write APIs or NuGet projects are implemented by this document.
> Other M3 decisions (OD-01…OD-13) remain as in [ARCHITECTURE-APPROVAL.md](ARCHITECTURE-APPROVAL.md). Merging #388
> did not accept provider implementation.

Normative ADR: [ADR-0027](../../architecture/adr/0027-content-studio-modular-ai-providers.md).  
BYOK/egress detail: [M3-PROVIDERS-BYOK.md](M3-PROVIDERS-BYOK.md) (updated for modular packages).  
Backlog: [M3-BACKLOG.md](M3-BACKLOG.md) M3.2.1–M3.2.7.

## 1. Goals

1. **Customer-owned API keys** only; no UMBFY-hosted inference requirement.
2. **Independent NuGet packages** per provider; install only what is needed.
3. **Automatic discovery** of installed, compatible providers in the backoffice Settings UI.
4. **Core without AI** remains fully useful for schema intelligence, inventory and provisional health/SEO.
5. **Centralised** credentials, consent, authorization and task routing in Content Studio core.
6. **No vendor types** in core or Abstractions public contracts.

## 2. Package map

```text
src/Extensions/ContentStudio/
  UMBFY.Umbraco.ContentStudio/                 # core (exists)
  UMBFY.Umbraco.ContentStudio.AI.Abstractions/   # when M3.2.1 authorised (illustrative path)
  UMBFY.Umbraco.ContentStudio.AI.OpenAI/       # M3.2.3 (OD-03 Accepted; first wave)
  UMBFY.Umbraco.ContentStudio.AI.Gemini/       # when M3.2.4 authorised (follow-on PR)
  UMBFY.Umbraco.ContentStudio.AI.Ollama/       # when M3.2.5 authorised (follow-on PR)
  # Later (do not scaffold empty): Anthropic, AzureOpenAI, DeepSeek
```

| Package id | Ships with core? | Notes |
| --- | --- | --- |
| `UMBFY.Umbraco.ContentStudio` | — | Never depends on concrete `AI.*` packages |
| `UMBFY.Umbraco.ContentStudio.AI.Abstractions` | Optional NuGet; core references it when AI features compile | Lightweight; no vendor SDKs |
| `UMBFY.Umbraco.ContentStudio.AI.OpenAI` | Separate | First-wave target |
| `UMBFY.Umbraco.ContentStudio.AI.Gemini` | Separate | First-wave target |
| `UMBFY.Umbraco.ContentStudio.AI.Ollama` | Separate | First-wave / self-hosted target |
| `UMBFY.Umbraco.ContentStudio.AI.OpenAICompatible` | Separate | Any Chat Completions compatible or self-hosted service (ADR-0025) |
| `UMBFY.Umbraco.ContentStudio.AI.OpenRouter` | Separate | One key for the models of many makers, free and paid. Shares the internal Chat Completions source with the package above |
| `…AI.Anthropic`, `…AI.AzureOpenAI`, `…AI.DeepSeek` | Separate later | Names reserved; empty projects forbidden until backlog Accepted |

## 3. Dependency diagram

```mermaid
flowchart TB
  subgraph host [Customer Umbraco host]
    Core[ContentStudio core]
    Abs[AI.Abstractions]
    OAI[AI.OpenAI]
    Gem[AI.Gemini]
    Oll[AI.Ollama]
  end
  Shared[UMBFY.Umbraco.Shared]
  Umb[Umbraco CMS]
  Core --> Shared
  Core --> Umb
  Core --> Abs
  OAI --> Abs
  Gem --> Abs
  Oll --> Abs
  OAI -.->|HTTP only| ExtOAI[Customer OpenAI account]
  Gem -.->|HTTP only| ExtGem[Customer Gemini account]
  Oll -.->|HTTP only| ExtOll[Local Ollama]
```

Forbidden edges: Core → OAI/Gem/Oll; OAI ↔ Gem; any AI.* → Core / Hub / Starter Kit / Web / Shared (Abstractions preferably has **no** Shared reference).

## 4. Abstraction contract (illustrative)

Capability-specific interfaces (names placeholders; not implemented):

| Contract | Responsibility |
| --- | --- |
| `IContentStudioAiProvider` | Stable `ProviderId`, display metadata, contract version, auth modes, capability set |
| `IAiConnectionTester` | Health/connection test **without** site content |
| `IAiModelCatalog` | Optional model listing; manual model id always allowed |
| `IAiTextGenerator` | Free-text generation |
| `IAiStructuredGenerator` | Structured output (schema constrained; package validation authoritative) |
| `IAiImageGenerator` | Optional; absent, or no image model on the connection ⇒ pictures are not offered |
| `IAiVisionAnalyzer` | Not built |
| Usage / cost helpers | Token usage reporting; optional customer price table for **estimates** |

Configuration uses **declarative descriptors** (field id, type, required, validation regex, help text key) — never
provider-supplied HTML/JS.

Metadata **must not** include credentials. Secrets are supplied only through core's write-only connection APIs.

**Compatibility:** Abstractions is additive within a major version. Providers declare `MinContractVersion` /
`MaxContractVersion`. Registry rejects incompatible registrations without disabling core intelligence.

## 5. Registration and discovery

1. Provider package ships an Umbraco composer / `IUmbracoBuilder` extension:
   `builder.AddContentStudioAiProvider<TProvider>()`.
2. Registration adds the provider and its capability implementations to DI with a unique `ProviderId`
   (e.g. `umbfy.contentstudio.ai.openai`).
3. At startup (and on Settings load), core registry:
   - resolves all `IContentStudioAiProvider`;
   - validates uniqueness, contract version, metadata completeness, auth modes, capabilities;
   - marks invalid entries `Unavailable` with a safe reason.
4. **No** `Assembly.Load` from paths, **no** MEF directory plugins, **no** downloading packages at runtime.
5. A throwing provider constructor or registration must be caught at registry build so **inventory/health stay up**.

## 6. Centralised credentials and connections

Owned by **core** (subject to OD-04 acceptance before implementation):

- Connection entity: id, display name, `ProviderId`, enabled flag, non-secret settings (endpoint, model defaults),
  credential ciphertext, revision, timestamps.
- Multiple connections **per** provider id.
- Write-only key create/replace/delete; masked status only on GET.
- Data Protection per-credential purpose; durable key-ring canary; fail-closed (ADR-0026 §7).
- Transmission consent per connection + site (OD-05); egress/SSRF gate before any HTTP (M3-PROVIDERS-BYOK).
- Providers receive `ResolvedProviderConnection` (in-memory secret + settings) only for the authorised call;
  they never open their own credential store.

Uninstalled provider: connections remain until admin deletes; UI shows **Provider package not installed**; operations
using those connections fail with actionable config error — **never** silent switch.

## 7. Backoffice Settings (discovered providers only)

Native Lit / UUI / TypeScript in the **core** client:

| Surface | Behaviour |
| --- | --- |
| Empty state | No Abstractions providers registered → explain install NuGet (`dotnet add package UMBFY.Umbraco.ContentStudio.AI.…`) |
| Installed list | Only discovered + compatible providers |
| Connections | Name, enable, endpoint fields from descriptor, key replace, test, capabilities, validation errors |
| Defaults / routing | Default connection; per-task route (content generation, SEO metadata, translation, structured composition, image gen/analysis, future social copy) |
| Missing package | Saved connection whose `ProviderId` is absent |
| Disabled / unhealthy | Shown; not selectable for new jobs |

Server validates every write. Do **not** ship disabled tabs for uninstalled providers. Do **not** render arbitrary
provider HTML/JS.

## 8. Task routing

| Task kind (examples) | Requires capability |
| --- | --- |
| Content generation | Text and/or Structured |
| SEO metadata | Structured (preferred) or Text |
| Translation | Text |
| Structured composition | Structured |
| Image generation | Image |
| Image analysis | Vision |
| Future social copy | Text (Marketing brief handoff — separate product) |

Routing picks the **configured** connection for that task. If missing, disabled, uninstalled, or capability mismatch →
fail with configuration error. **No automatic fallback** to another provider or connection without explicit admin
routing change and consent for that destination.

## 9. Independent packaging and versioning

Each shipped provider package:

- Dedicated csproj, README, CHANGELOG, install/upgrade/remove docs
- Depends on `AI.Abstractions` within a published range; Umbraco `[17.0.0,19.0.0)`
- Own unit tests + fake HTTP server fixtures; **no production keys in CI**; **no paid API calls in automated tests**
- Validated nupkg: no source maps with secrets; no core content; no sibling provider DLLs

Core nupkg verification: **zero** `ContentStudio.AI.OpenAI` (etc.) assemblies or PackageReference.

Upgrade: Abstractions minor bumps additive; provider majors align with Abstractions major. Incompatible provider left
installed → Unavailable, core healthy.

## 10. QA installation matrix

| # | Scenario | Expect |
| --- | --- | --- |
| 1 | Core only | Intelligence/health work; Settings empty state; no outbound AI |
| 2 | + OpenAI only | Discovers OpenAI; configure/test with fake server in CI |
| 3 | + Gemini only | Same for Gemini |
| 4 | + Ollama only | Same; private endpoint rules apply |
| 5 | Multiple providers | All listed; routing per task; no cross-talk |
| 6 | Remove provider package; connections remain | Missing-provider state; ops fail closed |
| 7 | Provider upgrade | Compatible continues; incompatible marked Unavailable |
| 8 | Incompatible contract version | Rejected at registry; core OK |
| 9 | Duplicate `ProviderId` | Second registration rejected/logged |
| 10 | Connection failure | Normalised error; scrubbed message; no secret leak |

Both Umbraco 17 and 18. Architecture tests for dependency direction. Deterministic fakes only in CI.

## 11. Marketing Automation path

- Marketing stays independent ([MARKETING-INTEGRATION.md](MARKETING-INTEGRATION.md)); **no** shared credential store;
  **no** project reference to Content Studio AI packages.
- Portable generation DTOs **may** later move to Shared **only** if Marketing becomes a second consumer and Shared
  release rules (ADR-0026 §1) are met — evaluated then, not now.
- Social publishing remains out of Content Studio.

## 12. Parallelism with M3.1

| Concern | Coordination |
| --- | --- |
| Migrations | Mapping tables (M3.1) and connection/credential tables (M3.2.2) are separate plans; do not speculate job tables into either PR |
| Authorization | Distinct policies: manage-mappings vs manage-providers; both deny-by-default |
| UI | Settings: Mappings vs Providers as separate views; no fake AI tabs before M3.2.6 |
| Abstractions | May ship before M3.1 completes; core AI UI remains empty until providers + OD-04/05 accepted |

## 13. Acceptance criteria (architecture)

1. ADR-0027 and this document describe dependency direction without Shared or sibling feature references.
2. OD-14 records owner-confirmed BYOK + independent packages; other OD rows unchanged unless owner edits them.
3. M3.2 split into M3.2.1–M3.2.7 with clear deps; M3.1 deps preserved.
4. No production code, empty provider projects, credentials or external calls in the docs PR.
5. Implementation after acceptance uses **separate** PRs per backlog item, not one large provider integration.
