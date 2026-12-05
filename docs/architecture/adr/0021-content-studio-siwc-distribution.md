# ADR-0021: Sign in with ChatGPT distribution for Content Studio (draft)

- **Status:** Proposed — blocked on OpenAI commercial eligibility and owner OD-15/OD-16  
- **Date:** 2026-12-05  
- **Scope:** Content Studio AI OpenAI authentication modes (API key + official ChatGPT account)  
- **Amends / complements:** [ADR-0018](0018-content-generation-schema-driven-byok.md),
  [ADR-0019](0019-content-studio-m3-architecture-amendments.md),
  [ADR-0020](0020-content-studio-modular-ai-providers.md)  
- **Feasibility:** [M3.8-SIWC-FEASIBILITY.md](../../packages/ContentStudio/M3.8-SIWC-FEASIBILITY.md)

## Context

The owner wants customers to connect eligible ChatGPT accounts to Content Studio without pasting an OpenAI API key,
while preserving BYOK API-key authentication. Content Studio is distributed as NuGet packages into **independently
hosted** customer Umbraco sites.

OpenAI’s Sign in with ChatGPT (SIWC) currently offers:

1. A **commercial partner** OIDC path (`oaiapp_` clients, exact registered callbacks, review/publish).  
2. An **open-source / locally hosted** dynamic-registration path for ChatGPT plan usage that OpenAI states is **not**
   the path for paid or remotely hosted apps.

Embedding a shared confidential OAuth client secret in the NuGet is unacceptable. Registering every customer callback
on a single partner client is not documented as self-serve. Introducing a UMBFY-hosted component touches the
“no mandatory cloud” posture from ADR-0018/0019 (which forbids mandatory UMBFY **inference**, but is silent on an
optional auth broker).

## Decision (proposed — not accepted)

1. **Do not** implement or advertise operational ChatGPT login until OpenAI commercial eligibility and a registered
   client exist for UMBFY Content Studio.  
2. **Do not** use the OSS dynamic-registration / loopback SIWC flow for commercial Content Studio installs.  
3. **Preserve** API-key BYOK as the default and fully supported OpenAI authentication mode.  
4. Owner chooses distribution via **OD-15**:
   - **D (default until eligibility):** defer SIWC UX; docs + interest form only.  
   - **A (likely commercial path):** optional **UMBFY authorization broker** that owns the registered redirect and
     confidential material; customer sites never embed client secrets; SIWC remains **optional**.  
   - **B/C:** only with written OpenAI confirmation they fit NuGet multi-tenant hosting.  
5. ChatGPT-plan connections are **personal-by-default** (bound to Umbraco principal + installation). Org-scoped sharing
   and unattended background generation require **OD-16** plus provider permission.  
6. Vendor-specific SIWC logic lives in `UMBFY.Umbraco.ContentStudio.AI.OpenAI`; reusable OAuth transaction/PKCE/state
   machinery may live in core/Abstractions only after OD-15 allows PR B.  
7. Identity consent, plan-usage consent, OD-05 transmission consent, ownership and background authorization stay
   **separate**. No silent billing-mode fallback.

## Consequences

- PR A ships assessment only.  
- PR B may add unadvertised OAuth foundations after OD acceptance.  
- PR C–E wait on OpenAI client publication + OD-15/16.  
- If OD-15 selects A, a follow-up ADR must specify broker hosting, tenancy, privacy, key custody, availability and
  Hub attestation before implementation.

## Non-goals

- UMBFY-resold inference.  
- Mandatory cloud for API-key customers.  
- Fake “connected” UI.  
- Harvesting browser/Codex credentials.

## Status

**Proposed.** Do not set Accepted until `harikrishna43` records OD-15/OD-16 and OpenAI eligibility is confirmed or
explicitly deferred (option D).
