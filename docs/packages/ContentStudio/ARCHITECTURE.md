# ContentStudio architecture (proposed)

## 1. Problem and product boundary

An editor should be able to answer: *What pages exist? What is missing? Which changes improve findability and usefulness? What can safely be drafted? Who approved an edit? Did it work?* ContentStudio supplies a single backoffice workflow for inventory, quality, SEO, structured drafting, media proposals and—later—aggregate search analytics.

**Standalone package:** `src/Extensions/ContentStudio/UMBFY.Umbraco.ContentStudio` once scaffolded with `scripts/New-Extension.ps1 -Name ContentStudio`; Umbraco 17 compilation and 17/18 testing, RCL and Lit/TypeScript/Vite client. Include Hub as a NuGet dependency and register through Shared interfaces; **no direct Hub, StarterKit, MediaOrder, ContentGuard, Web or Core project references**. An ordinary Umbraco website without other UMBFY extensions must work. Platform service is not required to analyse or draft.

**Independent of Umbraco.AI (ADR-0023):** Content Studio owns its AI abstractions, providers and orchestration (ADR-0027). Do **not** take direct or transitive dependencies on `Umbraco.AI` / `Umbraco.Cms.AI`. Umbraco.AI may be studied as a competitive and technical reference only. Deterministic features (including website knowledge extraction) must work with zero AI packages installed.

**Out of scope for the first version:** autonomous publishing, site-wide destructive rewrites, search-ranking guarantees, discovering individual visitor identity, replacing Umbraco's Content or Media trees, native integration with an undocumented UMBFY CLI command.

## 2. System boundaries

```mermaid
flowchart TB
  Editor["Authorised editor"] --> UI["Lit backoffice workspace"]
  UI --> API["ContentStudio management API"]
  API --> Scan["Schema and content discovery"]
  API --> Quality["Deterministic quality and SEO rules"]
  API --> Proposals["Proposal and approval engine"]
  Proposals --> Provider["Pluggable provider adapter"]
  Proposals --> Apply["Umbraco content/media services"]
  Scan --> Store["Local indexed snapshots and job store"]
  Quality --> Store
  Proposals --> Store
  Analytics["Optional analytics connectors"] --> Store
  UI --> Store
```

Arrows mean controlled interactions, not independent access from the UI to persistence. A background worker runs expensive scans and external calls; a lightweight controller reads cached results. All mutating operations reauthorise at execution time.

| Layer | Responsibilities | Must not do |
| --- | --- | --- |
| Backoffice UI | Dedicated Content Studio section (M3.10.1+), shared Studio context (authorized website/culture), guided onboarding readiness (M3.10.3), inventory, page audits, proposal diff, apply/revert, settings, job progress; contextual document workspace views. Future **M8 Translation & Localization Studio** will extend culture-aware destinations (not implemented in M3.10.x). | Direct Umbraco database writes or expose credentials; trust client context instead of backend auth |
| Management API | Authorisation, scoped queries, validation, paging, explicit commands | Run generation in GET/list endpoints |
| Discovery | Document/element types, aliases, mandatory flags, editor configuration, Block Grid allowed areas/types, cultures/segments | Infer unknown property formats |
| Component Intelligence (M4.1) | Read-only catalogue + Component Explorer: purpose/readiness, reverse area placement index, fingerprint cache; builds on schema discovery | AI calls, content writes, invent Block Grid JSON, create document types |
| Health/SEO | Versioned deterministic rules, issue evidence, guidance, explainable scoring | Claim actual search ranking or organic traffic |
| Proposal engine | Job orchestration, structured generation, validation, review states, conflict checking, audit | Publish or overwrite unseen content |
| Media | Existing media search/reuse, candidate asset and alt-text proposals, rights/attribution check | Download/upload untrusted files automatically |
| Integration adapters | Optional Shared authoring profiles; optional customer-owned provider and analytics | Depend on sibling package assemblies |
| Persistence | Indexed snapshots, proposal metadata, audit trail, cursors, caches | Store provider secrets or full analytics user identities |

## 3. Discovery and capability profile

Start with **document type → composition → property → editor/data type** introspection, plus configured Block Grid data types and permitted element/area aliases. Record supported primitives: short text, rich text, image slot, link slot, enum, number, date and nested composition. A profile includes the exact alias, constraints, allowed content/element types, culture/segment applicability and source. Priority: explicit site-owner guidance > optional Shared profile provider > schema constraints > safe fallback. Contradictions are surfaced; site-owner constraints are never silently overridden.

Candidate contract sketch (not public API yet):

```text
SiteProfile { siteRootKey, schemaFingerprint, cultures[], documentTypes[] }
TypeProfile { contentTypeAlias, purpose?, properties[], blockGrids[] }
PropertyCapability { alias, primitive, required, maxLength?, allowedValues?, supported, reason? }
BlockCapability { dataTypeKey, areaAlias?, elementAlias, settingsAlias?, min?, max?, renderHint? }
```

For a page, snapshot: content key, parent/site-root key, culture, segment where supported, draft/published version, invariant title/URL, content type alias, document state, block hierarchy, derived links and media references. Do **not** leak restricted subtrees into another user's inventory. Cache validity depends on a schema fingerprint and content version, with notifications invalidating affected snapshots.

### Choosing Block Grid layouts

The editor configuration is the **hard boundary**: only aliases and area layouts actually allowed for that property's data type may be proposed. Within the allowed set, choose by semantic role and content completeness:

| Intent | Preferred pattern, if the site's schema permits it | Safety rule |
| --- | --- | --- |
| Single clear proposition | Hero with headline, supporting copy, one CTA | Do not invent a CTA target |
| Feature/benefit overview | Feature cards or icon grid | Enforce allowed cardinality and length |
| Process or instructions | Steps / timeline | Preserve meaningful sequence and accessibility |
| Trust evidence | Testimonial, client logo or case-study card | Require supplied/verifiable evidence and usage rights |
| Common questions | FAQ accordion / Q&A blocks | Avoid fabricated answers to regulated questions |
| Related destinations | Link cards / navigation list | Resolve to existing permitted content or validated URLs |
| Images with narrative | Image/text split, gallery | Respect aspect ratio, focal point and alt-text intent |
| Long-form guidance | Rich-text sections, headings, callouts | Logical heading order; never add unsupported embedded HTML |

Rank candidates by semantic fit, required-field coverage, content density, reuse of existing media and accessibility, then select from allow-listed aliases. If no safe match exists, return **Unsupported layout** with explanation and a human choice—never write guessed `BlockValue` JSON. Preserve block keys and ordering for unchanged blocks, use supported Umbraco editor/conversion APIs, and validate the complete nested structure (layout, content, settings, areas, allowed types and min/max) against real data type configuration in both channels.

## 4. End-to-end workflows

```mermaid
flowchart TD
  Select["Select site and scope"] --> Inventory["Read schema and content"]
  Inventory --> Score["Calculate health and SEO findings"]
  Score --> Decide{"Draft change?"}
  Decide -- No --> Report["View evidence and export issues"]
  Decide -- Yes --> Draft["Build constrained proposal"]
  Draft --> Validate{"Schema and policy valid?"}
  Validate -- No --> Reject["Reject with reasons"]
  Validate -- Yes --> Review["Human review by field or block"]
  Review --> Apply{"Permission and version match?"}
  Apply -- No --> Stale["Mark stale; rebase or retry"]
  Apply -- Yes --> Save["Save draft, audit and offer revert"]
```

Generation steps: authorised brief → profile and scoped read-only context → provider-independent structured request → strict schema output → whole-proposal validation → reviewable side-by-side diff and source labels → explicit accept/reject selections → fresh permissions/version check → one controlled Umbraco save of accepted draft changes → audit/revert token. Partial **acceptance** is supported; partial **application after a failed write** is not. Publishing remains a separate native Umbraco action subject to existing workflows/guards.

Two state machines must be distinct:

- `Job`: `Queued → Running → Completed | Failed | Cancelled`; bounded retries, expiry, correlation ID, cost/usage report and cancellation.
- `Proposal`: `Draft → ReadyForReview → PartiallyAccepted | Rejected | Applied | Stale`; per-item decisions, immutable input/version snapshot, audit record. `Applied` only after successful draft save; a stale proposal cannot be applied without revalidation and explicit renewed review.

For bulk tasks, first show affected item count, estimated calls/cost/time and an enforceable cap. Run per-page proposals; no global transaction spanning multiple pages; report per-item outcomes with idempotency keys.

## 5. Scoring model

**Separate three concepts:** content quality, technical/editorial SEO readiness and later observed performance. Each deterministic dimension returns `score (0–100)`, `applicable`, `weight`, `ruleVersion`, issues, evidence and actionable remediation. **Not applicable is excluded from the weighted denominator**, never counted as zero. Overall scores are advisory and not actual search-engine rankings.

| Dimension | Illustrative checks | Proposed initial weight |
| --- | --- | ---: |
| Content completeness | Missing primary proposition, thin/missing body, stale facts flagged for review | 30% |
| SEO readiness | Meta title/description, canonical policy, indexability configuration, heading hierarchy | 30% |
| Accessibility/media | Alt-text appropriateness, link wording, image context, accessible block patterns | 20% |
| Structure and trust | Internal links, valid calls to action, evidence provenance, unsupported blocks | 20% |

These are **initial hypotheses**, not scientifically calibrated weights. Record rule and scoring versions; compare equal versions in dashboards. Distinguish `Unknown`, `Not applicable`, `Blocked by permissions` and `Fail`. Set page/site thresholds only after an owner-approved test set. Site score = weighted aggregation of assessable pages in the chosen scope, with coverage count, excluded count and distribution displayed. Keep draft and published scores separate.

## 6. Persistence, concurrency and safety

Suggested package-owned tables (names to finalise in migration design): `umbfyContentStudioSnapshot`, `...Score`, `...Job`, `...Proposal`, `...ProposalItem`, `...Audit`, `...IntegrationCursor`. Keys must include **site root, content key, culture, segment when applicable and content version** as required; jobs additionally include initiating principal, scope and idempotency key. Persist minimal excerpts only where necessary for a proposal diff; set retention and purge policy before implementation. Use package migrations that are idempotent on SQLite and SQL Server; scheduled-publisher/lease coordination or transactional lock on multi-node installs.

At apply time verify authenticated editor identity, content start-node scope, operation permission, target document type, current culture/segment, all constraints, page version and current block keys. Save with Umbraco content APIs, never raw content-table SQL. Use optimistic concurrency and explicit conflict UI. Revert is a **new authorised revision** based on stored before/after diff, not deletion or blind restoration; conflicts require human resolution. Audit who requested/generated/reviewed/applied/reverted and when (with IDs, not secrets or full provider prompts by default).

Secure boundaries: protected credentials through Data Protection with durable shared key ring; fail setup clearly if persistence is not safe. Limit provider egress by configured endpoints and SSRF controls; avoid secrets in responses/logs; redact private content; send only selected, permitted context and obtain organisation approval for external transmission. Treat source content and generation output as untrusted—including instructions embedded in documents, retrieved pages, filenames and alt text. Validate URL schemes, sanitize rich text, apply rate limits/quotas/timeout/cancellation and audit access. Limit who can configure credentials, run paid tasks and approve writes using separate policies. The package must degrade to read-only auditing when providers or analytics are unavailable.

## 7. Integration and evolution

- **Starter Kit:** optional `IUmbfyContentProfileProvider` guidance via Shared only when a real consumer exists, per ADR-0018. No Starter Kit reference. Adapter discovery from DI; alias-based immutable profiles.
- **Hub:** package registration, section availability, settings and diagnostics through Shared contracts; no Hub type usage.
- **Media:** query existing authorised media; use proposals for upload/crop/alt text, provenance, rights, moderation and human confirmation. AI-generated images stay private until a person approves them (ADR-0025).
- **Analytics:** optional later opt-in Search Console and site analytics connectors with OAuth/service credentials stored locally, least-privilege scopes, aggregated landing-page performance, queries where data is legitimately available and consent/privacy controls. Never promise individual visitor or exact query identity; providers may aggregate/suppress data. Treat these metrics separately from page content scores.
- **UMBFY CLI:** future optional automation interface must use stable application commands/APIs with the *same* permissions, validation, proposal and audit checks; do not assume the CLI already exposes commands. No bypassing the review gate from CLI, background worker or agent.

## 8. Design decisions to resolve before scaffold

1. Confirm ADR-0018 acceptance and final package ownership/licensing feature keys.
2. Choose package persistence and job scheduling idioms already proven in the repo; define retention, deletion and quota policy.
3. Decide how Umbraco draft/published variants, cultures, segments and protected start nodes affect read and write scopes.
4. Inventory first-class property editors and Block Grid converters supported in v1; document graceful unknown-editor handling.
5. Approve score rubric, audit data boundaries and external provider consent language with a real site pilot.

Architecture changes that conflict with an existing ADR require a superseding ADR, not an undocumented exception.
