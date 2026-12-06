# M4 architecture — Block Grid / page composition (design)

Companion to [M4.1-COMPONENT-INTELLIGENCE.md](M4.1-COMPONENT-INTELLIGENCE.md). **M4.1 only
implements the catalogue + explorer.** Later milestones build on that foundation.

## Goals

Safe, schema-driven page planning and Block Grid composition with human review. Draft-only apply.
Never invent unsupported editor serialization. Never auto-publish. Never create document types or
Data Types automatically.

## Building blocks (reuse)

| Concern | Existing foundation |
| --- | --- |
| Schema / Block Grid introspection | `ISchemaDiscoveryService`, `BlockEditorIntrospector` |
| Component catalogue | `IComponentIntelligenceService` (M4.1) |
| Strict JSON schemas | `StrictStructuredOutputSchema`, `GenerationJsonSchemaBuilder` (0.3.27) |
| Jobs / proposals / apply | M3 generation jobs, proposals, apply/revert |
| Auth / culture / website | Content Studio access + destination gates |
| Providers | AI.Abstractions + independently installable providers |

## Planned milestones

1. **M4.1 Component Intelligence** — catalogue, purpose, readiness, explorer (this PR).
2. **M4.2 Page planning** — structured plan of allowed components/areas from the catalogue; human editable.
3. **M4.3 Block compilation** — compile a plan into validated Block Grid candidates (allowed aliases/areas,
   settings types, column spans); reject unknown editors; preserve unchanged block keys.
4. **M4.4 Existing page ops** — improve/replace selected regions without destroying unsupported values.
5. **M4.5 New page creation** — create draft documents under authorized parents with culture rules.
6. **M4.6 Visual review + apply** — before/after review; draft apply + conflict-aware revert.

## Safety rules

- Website, culture and user authorization on every mutating path.
- Preserve authored content and unsupported property values.
- Complete candidate validation before any write.
- Provider calls only after consent + Data Protection readiness (same as M3).
- Nested schemas for Block Grid must pass strict structured-output validation before transmission.
