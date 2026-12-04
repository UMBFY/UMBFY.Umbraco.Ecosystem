# ContentStudio prompt threat model (M3.4)

> **Status:** Implemented policy for schema-driven generation.
> Package version **0.3.6**. Companion to [RICH-TEXT-SUBSET.md](RICH-TEXT-SUBSET.md) and [M3-ARCHITECTURE.md](M3-ARCHITECTURE.md) §4.3.

## Assets

| Asset | Trust | Handling |
| --- | --- | --- |
| Packaged instruction template (`content-studio-generation-v1`) | Trusted (shipped) | Never logged, audited or exported |
| Editorial brief | Untrusted customer text | `AiUntrustedSegment` labelled `editorial-brief` |
| Brand voice / guidance | Untrusted customer text | `AiUntrustedSegment` labelled `brand-voice` |
| Page property values | Untrusted customer text | `AiUntrustedSegment` labelled `property:{role}:{alias}:{kind}` |
| Model JSON output | Untrusted | Whole-output schema + Umbraco constraint validation; rich-text sanitiser |

## Threats and controls

1. **Prompt injection in page text / brief / filenames** — Instructions embedded in untrusted segments have no authority. The instruction block states that user segments are data only. Output channel is JSON Schema only (`additionalProperties: false`).
2. **Scope widening** — Generation plan is derived from explicit Valid mappings and supported text primitives before the call. Unsupported roles are reported, not guessed. Schema keys are role ids from the plan only.
3. **Permission / publish escalation via model output** — No content write path in M3.4. Completing a job only persists a `ReadyForReview` proposal. Apply/publish are out of scope.
4. **Secret leakage** — Credentials decrypt only inside `ResolveForOutboundAsync` for `ContentTransmission`. Audit/logs use scrubbed messages (`AiErrorSanitizer`). Proposal/job APIs never return credentials or raw prompts.
5. **Cross-tenant / restricted content** — Context assembler includes only plan-item property values from the authorised target document. Excluded document types return no property values and fail closed before a provider call.
6. **Markup / XSS in stored proposals** — Rich text is re-serialised to the documented subset; dangerous constructs reject the whole response.

## Explicit non-goals (this release)

- Storing raw prompts or raw provider responses
- Automatic provider failover
- Content apply, publish, or Block Grid generation
