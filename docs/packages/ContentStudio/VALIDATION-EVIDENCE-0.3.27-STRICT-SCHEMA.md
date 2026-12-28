# Validation evidence — Content Studio 0.3.27 strict structured output hotfix

Package set:

| Package | Version |
| --- | --- |
| `UMBFY.Umbraco.ContentStudio` | **0.3.27** |
| `UMBFY.Umbraco.ContentStudio.AI.Abstractions` | **0.3.1** |
| `UMBFY.Umbraco.ContentStudio.AI.OpenAI` | **0.1.1** |

Database schema **13** (unchanged). Provider contract **1.2** (unchanged).  
Branch `feature/content-studio-strict-json-schema-3f00`. PR #423.

## Defect

OpenAI rejected business-aware SEO generation:

`Invalid schema for response_format 'content_studio_schema': … Missing 'evidenceItemIds'.`

Root cause: `GenerationJsonSchemaBuilder` added `evidenceItemIds` to `properties` without `required`.

## Fix summary

| Area | Change |
| --- | --- |
| Schema builder | `required.Add("evidenceItemIds")` when business-aware |
| Strict contract | `StrictStructuredOutputSchema` recursive required/properties/`additionalProperties:false` |
| Output validator | Require evidence array when business-aware; empty OK; UUID/auth/max/dupe/unexpected checks |
| Prompts | Instruct empty `evidenceItemIds` when no evidence used |
| OpenAI adapter | Keyword compatibility preflight; map schema 400 → non-retryable `Configuration` |
| Executors | Skip retries on `!AiProviderException.Error.Retryable`; `ProviderConfiguration` failure kind |
| Packaging | Abstractions **0.3.1** (`AiProviderException`); OpenAI **0.1.1**; Content Studio nuspec depends on Abstractions **0.3.1** (Pack-Extension rewrite prevents Version cascade) |
| M4 | Foundation reusable; no Page Composer / Block Grid features in this hotfix |

## Automated validation (agent)

| Suite | Status |
| --- | --- |
| Content Studio U18 tests | **PASS** — 767/767 |
| Content Studio U17 tests (`-p:UmbracoChannel=17`) | **PASS** — 767/767 |
| OpenAI adapter tests (HTTP contract uses `GenerationJsonSchemaBuilder` → adapter) | **PASS** — 22/22 |
| Frontend Client vitest | **PASS** — 227/227 (`manifests` expects 0.3.27) |
| Architecture tests | **PASS** — 71/71 |
| Pack ContentStudio 0.3.27 + Validate-Package | **VALID** — nuspec `AI.Abstractions` **0.3.1** |
| Pack AI.Abstractions 0.3.1 | **PASS** |
| Pack AI.OpenAI 0.1.1 | **PASS** — nuspec `AI.Abstractions` **0.3.1** |
| NuGet clean install (local feed `/tmp/cs-nuget-feed-0327` → `/tmp/cs-nuget-clean-0327`) | **PASS** — resolved 0.3.27 / 0.3.1 / 0.1.1; provider descriptor + business-aware schema with `evidenceItemIds` required |
| NuGet upgrade (0.3.26 / 0.3.0 / 0.1.0 → 0.3.27 / 0.3.1 / 0.1.1) | **PASS** — `/tmp/cs-nuget-upgrade-0327`; `AiProviderException` loads; contract **1.2**; schema OK |
| Real OpenAI inference | **NOT RUN** — [OPENAI-OWNER-SMOKE-0.3.27-STRICT-SCHEMA.md](OPENAI-OWNER-SMOKE-0.3.27-STRICT-SCHEMA.md) |

Source-host Umbraco ProjectReference boots are out of scope for this packaging correction; NuGet graph + assembly load prove the shipped dependency set. Full disposable Umbraco host retest with the three-package set remains owner-gated with the smoke checklist.

## Nuspec dependency snapshot

```text
ContentStudio 0.3.27 → AI.Abstractions 0.3.1
AI.OpenAI 0.1.1      → AI.Abstractions 0.3.1
AI.Abstractions 0.3.1  → (DI abstractions only)
```

## Independent reviews

- QA / security: see prior PR #423 review notes; packaging correction is additive versioning only.
- Real OpenAI smoke remains owner-authorized.

## Explicit non-claims

- Real OpenAI smoke is **not** claimed passed.
- No merge, NuGet publish, or deploy from the agent.
