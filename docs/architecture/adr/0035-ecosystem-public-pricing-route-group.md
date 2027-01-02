# ADR-0035: Ecosystem platform: an anonymous, read-only `/api/public/v1` route group for pricing

- **Status:** Accepted (2027-01-02)
- **Date:** 2026-12-31
- **Scope:** Ecosystem platform (API, Portal)
- **Amends:** [ADR-0007](0007-ecosystem-platform-clean-architecture.md) (adds a fourth route group)

## Context

ADR-0007 gives the API three route groups: `/api/ecosystem/v1` (Hub), `/api/portal/v1` (customers, signed in) and
`/api/admin/v1` (operators). Every catalogue read sits behind the Portal sign-in, so a visitor had to create an
account and verify an email before seeing a single plan or price, and `portal.umbfy.com` opened on the login page.
That blocks the V1 goal that anyone can open the portal, see the plans and start one, free plans included.

## Decision

1. A fourth route group, `/api/public/v1`, for data anyone may read without signing in. It starts with one
   endpoint, `GET /api/public/v1/pricing`: active products that have at least one active plan, each plan with its
   active prices.
2. It is **read-only** and returns a **dedicated contract** (`PublicPricingProductDto`), not the signed-in DTOs, so a
   field added to the customer catalogue is never published by accident. It carries no SKUs, internal codes,
   statuses, entitlement wiring, price ids or payment-provider references.
3. It has its own per-address rate limit (`public-pricing`, 120 a minute in Production) and is served from a
   one-minute in-memory cache with `Cache-Control: public, max-age=60`, so anonymous traffic does not reach the
   database on every request. A catalogue change shows on the pricing page within a minute.
4. The Portal gets a public `/pricing` page (`[AllowAnonymous]`), and `/` sends visitors there instead of to the
   login page. Choosing a plan goes through sign-up or sign-in to the existing product page, where checkout, trials
   and free plans work as before: **buying still requires an account**, and nothing about checkout changes.
5. The chosen plan survives email verification in a short-lived, HttpOnly, SameSite=Lax cookie holding an
   app-relative path only (`SignUpIntent`); anything that could leave the site is ignored.

## Consequences

- Prices and plan names become public. Operators should treat publishing a plan as publishing its price.
- New public endpoints go in this group, each with the same rules: anonymous, read-only, its own contract, rate
  limited and cached. Anything that writes or reads customer data stays in `/api/portal/v1`.
- The Admin and Portal token rules from ADR-0007 are unchanged.
