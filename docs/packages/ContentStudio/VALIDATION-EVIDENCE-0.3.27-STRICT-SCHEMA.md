# Validation evidence — Content Studio 0.3.27 strict structured output hotfix

Package **0.3.27** / database schema **13** (unchanged). Branch `fix/content-studio-strict-json-schema-3f00`.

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
| M4 | Foundation reusable; no Page Composer / Block Grid features in this hotfix |

## Automated validation (agent)

| Suite | Status |
| --- | --- |
| Content Studio U18 tests | **PASS** — 767/767 |
| Content Studio U17 tests (`-p:UmbracoChannel=17`) | **PASS** — 767/767 |
| OpenAI adapter tests (incl. HTTP request schema contract) | **PASS** — 22/22 |
| Frontend Client vitest | **PASS** — 227/227 (`manifests` expects 0.3.27) |
| Architecture tests | **PASS** — 71/71 |
| NuGet pack / Validate-Package 0.3.27 | **PASS** — `UMBFY.Umbraco.ContentStudio.0.3.27.nupkg` |
| Real OpenAI inference | **NOT RUN** — [OPENAI-OWNER-SMOKE-0.3.27-STRICT-SCHEMA.md](OPENAI-OWNER-SMOKE-0.3.27-STRICT-SCHEMA.md) |

## Independent reviews

- QA: see PR comments / `content-studio-qa` agent output when attached.
- Security: see PR comments / `security-review` agent output when attached.

## Explicit non-claims

- Real OpenAI smoke is **not** claimed passed.
- No merge, NuGet publish, or deploy from the agent.
