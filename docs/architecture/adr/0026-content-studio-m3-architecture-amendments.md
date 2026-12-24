# ADR-0026: Amendments to ADR-0018 for Content Studio M3

- **Status:** Accepted — 2026-12-04, owner M3.2.2B task brief (OD-01, all nine amendments)
- **Date:** 2026-12-03
- **Scope:** Repo (Content Studio), Shared (sequencing only), Starter Kit (optional consumer later)
- **Amends:** [ADR-0018](0018-content-generation-schema-driven-byok.md) (does **not** supersede it)
- **Product decisions:** [OWNER-DECISIONS.md](../../packages/ContentStudio/OWNER-DECISIONS.md) OD-01…OD-13
- **Approval checklist:** [ARCHITECTURE-APPROVAL.md](../../packages/ContentStudio/ARCHITECTURE-APPROVAL.md)

## Context

[ADR-0018](0018-content-generation-schema-driven-byok.md) remains the architectural baseline for schema-driven,
customer-credential (BYOK), proposal-based content generation. When this ADR was written ADR-0018 was still
**Proposed**; merging the M3 readiness documentation
([UMBFY/UMBFY.Umbraco.Ecosystem#387](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/pull/387)) did **not** accept it.
The owner accepted ADR-0018 together with this ADR on 2026-12-04 (OD-01).

OD-01 asked for an **amending** ADR rather than a quiet rewrite of ADR-0018, so that the owner can accept, amend or
reject the clarifications explicitly. The open questions were: Shared contract consumer rules and release order;
legal-sounding data-processing wording; provider error surfacing; package-owned persistence; granular authorization;
retention; durable credential protection and fail-closed behaviour; data-transmission boundaries; human approval and
reversible draft application.

This ADR states those amendments as rules. Detail for implementation stays in the Content Studio M3 documents; this
record is the decision surface.

## Decision

Until the owner records acceptance (this ADR and the linked OD-* rows), **no M3 implementation that depends on these
rules may proceed** beyond documentation. Acceptance of a **subset** of OD-* rows only authorises the capabilities those
rows gate (see [ARCHITECTURE-APPROVAL.md](../../packages/ContentStudio/ARCHITECTURE-APPROVAL.md)).

### 1. Shared contract: consumers and release sequencing

- Shared remains **additive-only** and still requires **two or more real consumers** before a new public type is
  published (existing Shared / Hub rules).
- **Content Studio (reader) + Starter Kit (implementer)** would satisfy the two-consumer rule **when both ship in the
  same Shared release train**, with Shared published before Hub/packages that take the new contract.
- Until that release exists, Content Studio **must not** introduce `IUmbfyContentProfileProvider` (or equivalent) into
  Shared. Site-specific semantic mappings and guidance live in **package-owned** storage (OD-09). Optional package
  profile providers remain a **later**, separately approved Shared change.
- Recording a contract shape in ADR-0018 is not a licence to add it to Shared early.

### 2. External data processing (architectural claim only)

- Replace absolute legal characterisation with an **architectural** claim: in the BYOK design, UMBFY does **not**
  operate an inference service that receives customer content; content leaves the customer's installation only toward
  **customer-configured** provider endpoints the customer authorises.
- Whether any party is a "processor", "controller" or similar under a given law depends on the customer's deployment,
  contracts and actual data flows. That characterisation is **out of scope** for this ADR and for package docs.
- Do not claim "UMBFY is not a processor of customer content" as a settled legal fact in ADRs, UI or marketing copy
  derived from this decision.

### 3. Sanitized provider error reporting

- User-facing and logged provider failures use the provider message **after** secret scrubbing (credentials, tokens,
  Authorization headers), prompt/body redaction, and a length cap.
- Do **not** echo raw HTTP bodies, request payloads, or internal prompts. "Verbatim" in ADR-0018 means
  **sanitized** provider text, not an unfiltered passthrough.

### 4. Package-owned persistence

- Content Studio may own **additive, forward-only** migrations for its own tables on **SQL Server and SQLite**
  (mappings, guidance, audit; later jobs/proposals/credentials when those OD rows are accepted).
- Do **not** store package configuration in Umbraco content nodes or Document Types, and do **not** write Umbraco
  content tables directly for configuration.
- Persistence for jobs, proposals and credentials is gated by OD-06 / OD-04 / OD-07 and must not be speculated into
  early mapping PRs.

### 5. Granular authorization

- Deny by default. Each Management API verb carries an explicit Content Studio policy.
- M3 capabilities use **layered** checks: Content Studio policy **and** native Umbraco node/start-node/culture
  permission where content is read or written.
- Mapping management, provider/consent management and history views are **separate** from Content read. Administrator
  (or equivalent manage) policy is the default for mapping and provider administration (OD-08).
- Existing read-only inventory/health protections must not be weakened when write/config endpoints are added.

### 6. Retention

- Package-stored jobs, proposals, before/after values, audit and usage are subject to **documented retention defaults**
  and administrator purge (OD-07). Prompts and raw provider output are not stored by default.
- Retention is an explicit product requirement, not an afterthought of the first migration.

### 7. Durable credential protection and fail-closed behaviour

- Customer credentials are protected with ASP.NET Core Data Protection, write-only APIs, masked status, and never
  returned by any API or logged.
- Without a **durable, multi-node-compatible** key ring (and the operator attestation the product requires), credential
  features **fail closed**: no store, no decrypt, no outbound provider call. Ephemeral rings must be detected at setup.
- Aligns with ADR-0015 for secrets and with OD-04.

### 8. Data transmission boundaries

- No required UMBFY cloud dependency for generation.
- Outbound calls only from authorised backoffice or background work, never the render path (ADR-0015).
- Generation requires **explicit, versioned, revocable** transmission consent per provider connection and site
  (OD-05), plus egress allowlisting and SSRF protections (see M3 provider design).
- Consent copy is owner/legal-approved; package docs must not invent legal assurances.

### 9. Human approval and reversible draft changes

- Generation produces reviewable proposals only. A permitted human accepts or rejects **per field** (or per approved
  unit). Invalid provider output is rejected **whole**; never partially applied.
- Accepted changes save as an Umbraco **draft** only through supported content APIs. **Never** auto-publish.
- Applied changes are auditable and reversible within retention (per-field revert where the value still matches),
  after fresh authorization and concurrency checks (OD-10).

### Compatibility with ADR-0018 core

Unchanged and restated: schema-driven capability; closed generation primitives; schema-constrained model output;
proposal-before-write; customer-owned credentials; provider adapters; no render-path generation; optional Shared
profiles **later** under the sequencing rules above.

## Consequences

- Owner can accept ADR-0018 **together with** these amendments (OD-01), or accept/reject/defer individual OD-* rows
  without silent reinterpretation of ADR-0018.
- M3.1 (semantic mapping) remains blocked until OD-01, OD-08, OD-09 and applicable persistence/audit/retention
  decisions are **Accepted** and merged.
- Shared stays free of speculative Content Studio contracts.
- Docs and UI must use architectural privacy language, not absolute legal claims.
- Security tests grow with each new verb; they must not be relaxed to accommodate configuration APIs.

## Enforced by

- Owner checklist: [ARCHITECTURE-APPROVAL.md](../../packages/ContentStudio/ARCHITECTURE-APPROVAL.md)
- Decision record: [OWNER-DECISIONS.md](../../packages/ContentStudio/OWNER-DECISIONS.md) (per-decision status; OD-02,
  OD-03 and OD-10…OD-13 remain Proposed)
- M3 design (non-normative detail): [M3-ARCHITECTURE.md](../../packages/ContentStudio/M3-ARCHITECTURE.md) and siblings
- Architecture tests: package references Shared and Umbraco only ([ADR-0002](0002-dependency-boundaries.md))
- Package tests: policy-per-verb, no credential leak and fail-closed key ring (M3.2.2B, `ContentStudioSecurityTests`,
  `SecretLeakageTests`, `AiKeyRingHealthTests`); future: draft-only apply, whole-output rejection
- [ADR-0009](0009-licensing-signed-offline-licences.md), [ADR-0015](0015-render-path-no-external-calls.md),
  [ADR-0018](0018-content-generation-schema-driven-byok.md)
