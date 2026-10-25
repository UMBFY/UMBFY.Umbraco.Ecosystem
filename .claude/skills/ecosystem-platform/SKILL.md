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
  `/api/portal/v1` (customers, `PortalBearer`), `/api/admin/v1` (operators, `AdminBearer`).
- Background services in the API: commercial outbox, dunning, notification scheduler, database backups.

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
