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
| Component catalogue (global) | `IComponentIntelligenceService.GetCatalogueAsync` (M4.1) |
| Scoped composition capabilities | `GetScopedCatalogueAsync` (M4.1) — M4.2 input |
| Strict JSON schemas | `StrictStructuredOutputSchema`, `GenerationJsonSchemaBuilder` (0.3.27) |
| Jobs / proposals / apply | M3 generation jobs, proposals, apply/revert |
| Auth / culture / website | `IContentStudioAccessService`, `IBusinessCultureCatalog`, destination gates |
| Providers | AI.Abstractions + independently installable providers |

## Ownership boundaries

| Owner | Owns | Must not own |
| --- | --- | --- |
| Schema discovery | Installation-wide Data Type / content-type fingerprints | Site permission decisions, content values |
| Component Intelligence (M4.1) | Purpose, readiness, placement, dependency graph, scoped filter | Page plans, AI calls, writes |
| Page planning (M4.2) | Structured plan of allowed components/areas | Block identity minting, apply |
| Block compilation (M4.3) | Validated Block Grid candidates, server-owned udi/keys | Publishing |
| Apply / revert (M3.6 / M4.6) | Draft writes, conflict detection, revert | Schema mutation |

## Global vs scoped catalogue (M4.1 contract)

- **Global** (`GET …/component-intelligence`): installation-wide schema metadata. Cached by schema
  fingerprint. Contains no content values and is **not** website/culture permission scoped.
  Suitable for schema exploration and tooling.
- **Scoped** (`GET …/component-intelligence/scoped`): authorized composition capabilities for
  `siteRootKey` + culture (+ optional parent, document type, Block Grid/List property). Validates
  native Browse and language authorization. Never caches permission-sensitive results in the global
  schema cache. **M4.2 must consume scoped capabilities**, not the global catalogue alone.

Document Type → Property → Data Type → Allowed Blocks → Settings → Areas → nested dependencies are
preserved per Data Type. Multiple Block Grid properties on one document type are never merged.

## Allowance and readiness semantics

- Area `specifiedAllowance`: empty JSON array ⇒ **open**; missing/typed-without-payload ⇒ **unknown**;
  non-empty ⇒ **restricted**. Unknown never silently becomes prohibited for introspection, but
  **unknown placement blocks automatic composition**.
- Generation readiness is multi-dimensional (text, mandatory, settings, references, nested,
  validation, placement). Supported capability ≠ resolved value. Mandatory deterministic fields
  without discoverable defaults are not Ready.

## Planned milestones (M4.1–M4.8)

> **M4.3 to M4.8 are proposed for replacement** by [CONTENT-ENGINE-DESIGN.md](CONTENT-ENGINE-DESIGN.md) (ADR-0025).

1. **M4.1 Component Intelligence** — catalogue, purpose categories, multi-dimension readiness,
   scoped explorer (this PR).
2. **M4.2 Page planning** — structured page plan of allowed components/areas from scoped catalogue;
   human editable; no writes.
3. **M4.3 Native block compilation** — compile a plan into validated Block Grid/List candidates
   (allowed aliases/areas, settings types, spans); reject unknown editors; **server-owned block
   identities** (UDI/key minting); preserve unchanged block keys.
4. **M4.4 Existing page ops** — improve/replace selected regions without destroying unsupported
   values; conflict handling when draft diverges.
5. **M4.5 New page creation** — create draft documents under authorized parents with culture rules;
   idempotency keys; discover allowed child types without speculative writes (uses M4.1 parent browse).
6. **M4.6 Visual review + draft apply** — before/after review; draft-only application; conflict-aware
   safe revert; never publish.
7. **M4.7 Partial failure recovery** — resume/compensate when multi-block apply partially fails;
   retain audit + revert checkpoints.
8. **M4.8 Hardening / operator UX** — schema-change detection UX, composition diagnostics, acceptance
   packs for U17/U18 dual-channel.

## Structured page plan (M4.2 contract sketch)

```json
{
  "schemaFingerprint": "…",
  "siteRootKey": "…",
  "culture": "en-US",
  "target": { "documentTypeKey": "…", "propertyTypeKey": "…", "dataTypeKey": "…" },
  "blocks": [
    {
      "clientTempId": "…",
      "contentTypeKey": "…",
      "placement": { "kind": "root|area", "areaKey": "…", "parentClientTempId": null },
      "settingsContentTypeKey": null,
      "propertyIntents": []
    }
  ]
}
```

Plans reference **area keys** (not aliases alone) and per-property Data Type keys.

## Native block compilation & identities (M4.3)

- Compile only against scoped allowed blocks for the target Data Type.
- Server mints content/settings UDIs; clients may send temporary ids that the server maps.
- Validation before any write: allowance, spans, min/max counts, mandatory unresolved requirements,
  unknown constraints ⇒ reject automatic composition.

## Existing page conflict handling (M4.4)

- Compare draft version / update stamps before apply.
- Preserve unsupported property values byte-for-byte when not in the plan.
- Surface conflicts for human resolution; never clobber silently.

## New page authorization & idempotency (M4.5)

- Browse on parent + culture + Content Studio create/generate policies.
- Allowed child document types from schema under authorized parent (M4.1 discovery, no writes).
- Idempotency key on create; repeat requests return the same draft identity.

## Partial failure recovery (M4.7)

- Apply checkpoints per block/property batch.
- On failure: stop, record applied subset, enable revert to pre-apply snapshot.
- No automatic publication as a recovery strategy.

## Visual review & draft-only apply (M4.6)

- Human review of compiled candidates before apply.
- Draft-only writes; safe revert using M3.6 apply store patterns.
- No schedule/publish/unpublish from composition paths.

## Strict structured-output foundation (0.3.27)

Reuse `StrictStructuredOutputSchema` / `GenerationJsonSchemaBuilder` for provider payloads where
applicable. **Do not assume** the current restricted schema grammar supports every future nested
composition case — M4.3+ may need grammar extensions with explicit owner approval.

## Threat model (M4)

| Threat | Mitigation |
| --- | --- |
| Cross-site catalogue leakage | Scoped endpoint requires Browse on site root; no content values |
| Culture bypass | `IBusinessCultureCatalog` on scoped paths |
| Merged unrelated allowances | Per-DataType graphs; never union block sets across properties |
| Silent prohibition from typed models | `AreaAllowanceKind.Unknown` vs Open/Restricted |
| Stale permission-sensitive cache | Global cache is schema-only; scoped results not stored there |
| Invented serialization | Unsupported editors remain unsupported; block automatic composition |
| Auto-publish / deploy | Draft-only; no publish APIs on composition paths |
| Prompt / AI exfiltration in M4.1 | No external AI calls in M4.1 |

## Dependency graph

```
SchemaDiscovery ──► BlockEditorIntrospector ──► ComponentIntelligence (global)
                                              └─► Scoped filter (auth) ──► M4.2 Page plan
                                                                        └─► M4.3 Compile
                                                                              └─► M4.4/5/6 Apply
```

## Acceptance criteria (M4.1)

- Dual-channel U17/U18 tests; Starter Kit + unrelated custom schema fixtures.
- Multiple Block Grid properties with different allowed blocks; same component in different Data Types.
- Open / restricted / unknown area semantics; nested dependencies with bounds.
- Multi-dimension readiness; purpose Strong/Possible/Ambiguous/Unclassified (no UI %).
- Scoped explorer with Studio context + stale-response protection.
- No AI calls, no content mutation, schema version 13 unchanged unless owner-approved.
- Requirements-to-test traceability in M4.1 doc / PR evidence.

## Safety rules

- Website, culture and user authorization on every mutating path (M4.2+).
- Preserve authored content and unsupported property values.
- Complete candidate validation before any write.
- Provider calls only after consent + Data Protection readiness (same as M3).
- Nested schemas for Block Grid must pass strict structured-output validation before transmission
  when a grammar exists for that shape.
