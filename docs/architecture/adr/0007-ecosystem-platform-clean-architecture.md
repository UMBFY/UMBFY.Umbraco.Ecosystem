# ADR-0007: Commercial platform as clean architecture with one API that owns the data

- **Status:** Accepted
- **Date:** 2026-10-25 (recorded)
- **Scope:** `src/Ecosystem`

## Context

UMBFY sells packages: catalogue, plans and prices, checkout, subscriptions, invoices, dunning, refunds, licences,
installations, release/update information, ratings, support and notifications. Customers and operators need separate
UIs with different trust levels.

## Decision

| Project | Role |
| --- | --- |
| `UMBFY.Ecosystem.Domain` | Entities and rules (organisations, plans, subscriptions, licences, installations, invoices…). No EF Core, no Umbraco. |
| `UMBFY.Ecosystem.Application` | Use cases, contracts, catalogue and security services. Depends on Domain and Shared. |
| `UMBFY.Ecosystem.Infrastructure` | EF Core persistence, payments (Stripe + test provider), licence signing, outbox, notifications, backups, seeding. |
| `UMBFY.Ecosystem.Api` | Minimal-API host. The **only** process that touches the database. Route groups: `/api/ecosystem/v1` (Hub ↔ platform), `/api/portal/v1` (customers), `/api/admin/v1` (operators). A fourth, anonymous and read-only group, `/api/public/v1` (public pricing), is added by [ADR-0035](0035-ecosystem-public-pricing-route-group.md). |
| `UMBFY.Ecosystem.Portal` | Customer Razor Pages app; calls the API over HTTP (`Portal:ApiBaseUrl`, must not be localhost in Production). |
| `UMBFY.Ecosystem.Admin` | Operator Razor Pages app; calls the API over HTTP. |
| `UMBFY.Ecosystem.Ui` | Razor class library shared by Portal and Admin: design tokens, light/dark theme, layout shell CSS, icon sprite, `umbfy-ui.js`, and tag helpers (`ui-icon`, `ui-alert`, `ui-empty`, `ui-status`) plus `UiFormat`/`UiStatus`. Presentation only: it references no `UMBFY.*` project, no Umbraco and no EF Core. |

- Separate JWT bearer schemes for portal users and operators (`PortalBearer`, `AdminBearer`); an operator token never
  authorises a portal call and vice versa.
- Side effects that leave the system (email, webhooks, payment follow-ups) go through the **commercial outbox**
  (`CommercialOutboxProcessor` / `CommercialOutboxHostedService`), processed with retries and a dead-letter state.
- Long-running work runs as hosted services in the API: outbox, dunning, notification scheduling, database backups.
- Payment providers sit behind factories (`PaymentProviderFactory`, `PaymentCatalogProviderFactory`); the test
  provider is for development and CI only.

## Consequences

- Portal and Admin can be redeployed or scaled without database credentials.
- New features add a use case in Application, an endpoint in Api, and a client call in Portal/Admin.

## Enforced by

- `tests/UMBFY.Umbraco.Architecture.Tests/EcosystemBoundaryTests.cs` (including `Ecosystem_Ui_Is_Presentation_Only`), `EcosystemCoreTests.cs`
- `tests/UMBFY.Ecosystem.*.Tests`
- Runbooks: [docs/runbooks](../../runbooks/README.md)
