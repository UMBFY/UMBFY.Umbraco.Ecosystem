---
name: ecosystem-platform
description: Working on the UMBFY commercial platform in src/Ecosystem (API, Portal, Admin, Domain, Application, Infrastructure): endpoints, use cases, entities, EF Core migrations, payments, outbox, notifications, auth, licence issuing, installations and the Hub-facing /api/ecosystem/v1.
---

# UMBFY commercial platform (ADR-0007, ADR-0008)

## Shape

- `Domain` (entities/rules, no EF/Umbraco) → `Application` (use cases, contracts; + Shared) → `Infrastructure`
  (EF Core, payments, signing, outbox, notifications, backups) → `Api` (minimal APIs; the only DB owner).
- `Portal` (customers) and `Admin` (operators) are Razor Pages apps that call the API via typed HTTP clients
  (`Clients/`), never the database.
- Route groups: `/api/ecosystem/v1` (Hub ↔ platform: installations, activation, licences, updates, feedback),
  `/api/portal/v1` (customers, `PortalBearer`), `/api/admin/v1` (operators, `AdminBearer`), `/api/public/v1`
  (anonymous, read-only, own contract, rate limited and cached: the public pricing page; ADR-0035).
- Background services in the API: commercial outbox, dunning, notification scheduler, database backups.
- `Ui` is the shared presentation library for Portal and Admin (assets under `/_content/UMBFY.Ecosystem.Ui/`).
  It must stay presentation-only (`Ecosystem_Ui_Is_Presentation_Only`).

## Portal and Admin UI

One design system, two personalities (`data-app="portal|admin"` on `<html>`; theme via `data-theme`, toggled by
`umbfy-ui.js`). Build pages from the shared pieces instead of page-local CSS:

- Tag helpers: `<ui-icon name>`, `<ui-alert tone="info|success|warning|danger" message>` (renders nothing when the
  message is blank, so `ErrorMessage`/`Banner` need no `@if`), `<ui-empty icon title message level compact>` (use
  `level="3"` inside a section that already has an `h2`), `<ui-status value [label] [tone]>`.
- Formatting: `UiFormat.Money(minor, currency)` for every amount (never print minor units),
  `UiFormat.RelativeTime` with the exact UTC in `title`, `UiFormat.Humanize` for enum-like values, `UiStatus.Tone`
  for badge colour. Extend `UiStatus` when a new status word appears; do not colour statuses per page.
- Patterns: list pages use `panel panel-flush` → `table-toolbar` (GET filters, Clear link) → `list-meta` →
  `table-wrap > data-table` → `ui-empty`; detail pages use `back-link` → `dash-grid` (main + `aside`) with `kv-list`
  panels; forms use `form-grid cols-2`, `form-field`, `form-hint`, `form-actions`; sibling pages use `tabs`.
- Admin: the topbar renders `ViewData["Title"]` as the page `h1`; pages do not add another `h1`.
- CSP is `script-src 'self'`: no inline scripts or handlers. Behaviour is attribute-driven in `umbfy-ui.js`:
  `data-confirm` on a destructive submit button, `data-autosubmit` on a filter select (keep a `<noscript>` submit),
  `data-copy-target` for copy buttons. Inline `style` is only for data-driven custom properties (`style="--w:40%"`).
- New icons go in `wwwroot/icons.svg` (24px stroke icons); an unknown name silently renders a blank icon, so check the sprite.
- Razor gotcha: never name a loop variable `page` (`@page` is a directive), and after bulk edits check for a stray
  `else`, which Razor renders as text instead of failing the build.

## Adding a feature

1. Domain: entity/value + invariants. No framework types.
2. Application: use-case service + request/response contracts.
3. Infrastructure: EF configuration in `Persistence/Configurations`, repository/service implementation, DI in
   `DependencyInjection`.
4. Migrations for **both** providers (needs the `dotnet-ef` tool: `dotnet tool install -g dotnet-ef`) (namespaces must match `Persistence.Migrations.Sqlite` / `.SqlServer`):

   ```bash
   cd src/Ecosystem/UMBFY.Ecosystem.Infrastructure
   dotnet ef migrations add <Name> -o Persistence/Migrations/Sqlite
   ECOSYSTEM_DB_PROVIDER=SqlServer ECOSYSTEM_SQLSERVER_CONNECTION="<local dev conn>" \
     dotnet ef migrations add <Name> -o Persistence/Migrations/SqlServer
   ```
   (`EcosystemDbContextFactory` picks the provider from `ECOSYSTEM_DB_PROVIDER` or `--provider SqlServer`.)
5. Api: endpoint in `Endpoints/{Ecosystem|Portal|Admin}Endpoints.cs` with the right auth policy.
6. Portal/Admin: client method + page.
7. External side effects (email, webhooks, payment follow-ups) go through the **outbox**, not inline.
8. Tests in `tests/UMBFY.Ecosystem.{Domain,Api,Infrastructure,Portal}.Tests`; boundaries in
   `tests/UMBFY.Umbraco.Architecture.Tests/EcosystemBoundaryTests.cs`.

## Rules

- Provider wiring only in `Persistence/EcosystemDbContextConfiguration.cs`.
- Portal and Admin tokens are never interchangeable; check the policy on every new endpoint.
- Never log secrets, tokens, licence keys or payment details; sanitise diagnostics (`DiagnosticsJsonSanitizer`).
- The test payment provider is for development/CI only.
- Licence signing goes through `IUmbfyLicenseSigner` (Key Vault in production; see `umbfy-licensing`).
- Operational procedures: `docs/runbooks/`, `docs/ecosystem/PRODUCTION-OPERATIONS.md`.
