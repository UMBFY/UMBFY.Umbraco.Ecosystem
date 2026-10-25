# ADR-0008: Platform persistence with EF Core on SQLite or SQL Server, provider-specific migrations

- **Status:** Accepted
- **Date:** 2026-10-25 (recorded)
- **Scope:** `src/Ecosystem/UMBFY.Ecosystem.Infrastructure`

## Context

Developers and CI need a zero-setup database; production needs SQL Server with retries and backups.

## Decision

- One `EcosystemDbContext`. The provider is chosen by configuration (`EcosystemDatabaseProvider.Sqlite` or
  `SqlServer`) in **one place only**: `Persistence/EcosystemDbContextConfiguration.cs`. Nothing else calls
  `UseSqlite`/`UseSqlServer` at runtime.
- Migrations are kept **per provider** in separate namespaces
  (`Persistence.Migrations.Sqlite`, `Persistence.Migrations.SqlServer`). A schema change adds a migration for both.
- SQL Server uses connection resiliency (bounded retry count and delay from options).
- `EcosystemDatabaseStartupValidator` checks the database on start; `DatabaseBackupHostedService` takes backups.

## Consequences

- Provider-specific SQL in queries is avoided; anything that must differ goes through the provider switch.
- CI runs the platform tests against SQL Server too (the `ecosystem-sqlserver` job).

## Enforced by

- `.github/workflows/ecosystem.yml`
- `tests/UMBFY.Ecosystem.Infrastructure.Tests`
- [docs/ecosystem/BACKUP-RESTORE.md](../../ecosystem/BACKUP-RESTORE.md)
