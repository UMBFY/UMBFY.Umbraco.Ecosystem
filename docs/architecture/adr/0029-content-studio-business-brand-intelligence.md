# ADR-0029: Content Studio business and brand intelligence

- **Status:** Accepted for M3.9 deterministic foundations (OD-17/OD-18) — 2026-12-05  
- **Date:** 2026-12-05  
- **Scope:** Content Studio business profiles, brand guidelines, knowledge provenance, website assignment  
- **Amends / complements:** [ADR-0018](0018-content-generation-schema-driven-byok.md),
  [ADR-0026](0026-content-studio-m3-architecture-amendments.md),
  [ADR-0027](0027-content-studio-modular-ai-providers.md),
  [ADR-0028](0028-content-studio-siwc-distribution.md)  
- **Package design:** [M3.9-BUSINESS-INTELLIGENCE.md](../../packages/ContentStudio/M3.9-BUSINESS-INTELLIGENCE.md)

## Context

Content Studio today generates property-level proposals from schema mappings and optional BYOAI providers. Generation
quality improves when the model receives approved company facts, brand voice and website-derived knowledge — without
turning Content Studio into a UMBFY-hosted AI cloud or a Starter Kit-specific product.

M3.9 must:

1. Persist structured, versioned business and brand profiles (not a single free-text system prompt).  
2. Assign profiles independently to website roots with culture overrides.  
3. Track knowledge-source provenance for later deterministic extraction and AI-assisted discovery.  
4. Keep BYOAI, existing OpenAI API-key generation, OAuth-disabled defaults and package boundaries intact.  
5. Remain independent of Starter Kit aliases while remaining usable on the agency pilot site.

## Decision

1. **Package-owned domain.** Business/brand/knowledge tables, services and APIs live in
   `UMBFY.Umbraco.ContentStudio`. No Shared contract until a second consumer exists. No Starter Kit / sibling package
   references.
2. **Structured documents.** Profiles store typed JSON documents (`businessDocument`, `brandDocument`) with an
   explicit document schema version. Sections cover company, offerings, audiences, markets, objectives, verified
   facts, approved/prohibited claims, brand identity, voice, terminology, guidelines and SEO. Unstructured “dump
   everything into the prompt” storage is rejected.
3. **Multi-profile, per-site assignment.** Many profiles may exist. A website root has at most one active assigned
   profile. Assignment is explicit and audited.
4. **Culture inheritance.** Culture overrides store partial business/brand documents that merge over the profile
   baseline; missing override fields inherit.
5. **Deterministic first.** M3.9.1 ships CRUD, assignment, culture overrides, audit, permissions and migrations only.
   Website extraction, AI discovery, context budgets and UI workspace follow later PRs.
6. **Permissions.** Named Content Studio policies for view/manage profiles, brand, knowledge, discovery and suggestion
   review (OD-08 pattern). Initial bindings: view → Content section; manage/discovery/review → Settings section,
   layered with native Browse on named site roots.
7. **Security.** Optimistic concurrency on every mutating write. Cross-site isolation via site-root Browse checks.
   Knowledge sources never escape authorized site scope. Prompt injection and transmission consent remain governed by
   existing PROMPT-THREAT-MODEL / OD-05 when AI discovery lands. No new AI provider or credential store.
8. **BYOAI unchanged.** No operational ChatGPT login. OAuth foundation stays disabled by default. No mandatory cloud
   broker.

## Consequences

- Schema generation advances (additive migration).  
- Generation context assembly (M3.9.5) can resolve an approved profile without hardcoding document-type aliases.  
- Owner still decides licence gating (OD-02) and any later Shared promotion of the profile contract.

## Rejected alternatives

- Single free-text “company brief” field as the profile.  
- Hardcoding Starter Kit aliases into the domain.  
- Requiring a UMBFY-hosted knowledge/vector service for M3.9.  
- Silently auto-updating approved profiles from AI suggestions.
