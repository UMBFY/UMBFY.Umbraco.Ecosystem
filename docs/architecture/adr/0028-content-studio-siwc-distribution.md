# ADR-0028: Sign in with ChatGPT distribution for Content Studio (draft)

- **Status:** Accepted for distribution principles (OD-15/OD-16) — 2026-12-05; operational SIWC still blocked on OpenAI commercial eligibility  
- **Date:** 2026-12-05 (clarified BYOAI; OD-15/OD-16 Accepted same day)  
- **Scope:** Content Studio AI OpenAI authentication modes (customer API key + customer ChatGPT account)  
- **Amends / complements:** [ADR-0018](0018-content-generation-schema-driven-byok.md),
  [ADR-0026](0026-content-studio-m3-architecture-amendments.md),
  [ADR-0027](0027-content-studio-modular-ai-providers.md)  
- **Feasibility:** [M3.8-SIWC-FEASIBILITY.md](../../packages/ContentStudio/M3.8-SIWC-FEASIBILITY.md)

## Context

**Bring Your Own AI (BYOAI):** UMBFY must not purchase, provide, resell or share AI subscriptions. Each customer
connects **their own** AI provider account. For OpenAI that means:

1. Customer-owned API key (already shipping).  
2. Customer-owned ChatGPT account with authorized plan usage (M3.8 — blocked on official commercial eligibility).

Each customer consumes their own API credits or ChatGPT plan allowance. UMBFY charges for Content Studio software
licensing independently of AI consumption. Content Studio is distributed as NuGet packages into **independently
hosted** customer Umbraco sites.

OpenAI’s Sign in with ChatGPT (SIWC) currently offers:

1. A **commercial partner** OIDC path (`oaiapp_` clients, exact registered callbacks, review/publish).  
2. An **open-source / locally hosted** dynamic-registration path for ChatGPT plan usage that OpenAI states is **not**
   the path for paid or remotely hosted apps.

Embedding a shared confidential OAuth client secret in the NuGet is unacceptable. A centralized UMBFY service must
**not** be assumed mandatory: prefer direct customer-installation ↔ OpenAI authentication wherever officially
supported. An optional callback broker is considered only if OpenAI’s commercial rules make direct redirects
technically required — and that broker must never fund customer inference.

Owner clarification (2026-12-05) is **not** OpenAI partner approval and **not** acceptance of a mandatory broker.

## Decision (Accepted for distribution / tenancy — 2026-12-05)

1. **BYOAI is the product direction.** No shared UMBFY ChatGPT subscription or OpenAI API key for customer workloads.  
2. **Do not** implement or advertise operational ChatGPT login until OpenAI commercial eligibility and a registered
   client exist for UMBFY Content Studio.  
3. **Do not** use the OSS dynamic-registration / loopback SIWC flow for commercial Content Studio installs.  
4. **Preserve** customer-owned API-key authentication as a fully supported OpenAI mode (available with or without SIWC).  
5. Prefer **direct** authentication and inference between the customer-hosted Umbraco installation and OpenAI.  
6. Owner chooses distribution via **OD-15** (priority order):
   - **D (until eligibility):** defer SIWC UX; API-key BYOAI only; interest form / partner verification.  
   - **Direct install auth (preferred commercial path):** customer host completes OIDC+PKCE; tokens DP-stored on that
     install; inference install → OpenAI. Requires OpenAI-written support for the redirect/client model.  
   - **Optional callback broker (fallback only):** if OpenAI requires fixed central redirect URI(s). Broker performs
     OAuth callback/code exchange for installation/user-bound transactions and hands credentials back to the install.
     It does **not** run inference, does **not** bill OpenAI for customer usage, and is **not** mandatory for API-key
     customers. Requires a follow-up broker ADR before implementation.  
   - **Per-customer OAuth app:** optional when customers can register their own `oaiapp_`.  
7. ChatGPT-plan connections are **personal-by-default** (bound to Umbraco principal + installation). Multiple
   independent customer accounts/installations must not share credentials. Org-scoped sharing and unattended
   background generation require **OD-16** plus provider permission.  
8. Vendor-specific SIWC logic lives in `UMBFY.Umbraco.ContentStudio.AI.OpenAI`; reusable OAuth transaction/PKCE/state
   machinery may live in core/Abstractions only after OD-15 allows PR B.  
9. Identity consent, plan-usage consent, OD-05 transmission consent, ownership and background authorization stay
   **separate**. No silent billing-mode fallback.

## Consequences

- PR A ships assessment only.  
- PR B may add unadvertised OAuth foundations after OD acceptance.  
- PR C–E wait on OpenAI client publication + OD-15/16.  
- Broker implementation is gated on documented necessity, not on convenience.

## Non-goals

- UMBFY-resold or UMBFY-funded inference.  
- Mandatory cloud for API-key customers.  
- Shared platform ChatGPT / API credentials.  
- Fake “connected” UI.  
- Harvesting browser/Codex credentials.

## Status

**Accepted (distribution principles only) — 2026-12-05** with OD-15/OD-16. Authorises provider-independent OAuth
foundation work. Operational Continue with ChatGPT / commercial client publication remain blocked until OpenAI
eligibility is confirmed. Optional broker implementation still requires a separate ADR if OpenAI proves necessity.
