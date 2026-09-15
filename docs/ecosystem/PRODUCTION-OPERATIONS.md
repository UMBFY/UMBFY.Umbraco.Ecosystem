# Ecosystem production operations

## Production database

**SQL Server / Azure SQL is required in Production.**

| Environment | Provider | Notes |
|---|---|---|
| Development / tests | SQLite allowed | Fast local iteration |
| Production | SQL Server required | Prefer Azure SQL for hosted production |

Configure:

```json
{
  "ConnectionStrings": {
    "Default": "<set via secret store / env — never commit>"
  },
  "Ecosystem": {
    "Database": {
      "Provider": "SqlServer",
      "ApplyMigrationsOnStartup": false,
      "SqlServerMaxRetryCount": 5,
      "SqlServerMaxRetryDelaySeconds": 30,
      "ManagedBackupNotes": "Azure SQL PITR retention = 7–35 days (set in portal)."
    }
  }
}
```

Production startup **rejects**:

- `Provider=Sqlite`
- missing `ConnectionStrings:Default`
- SQLite file fallback (`Data Source=umbfy-ecosystem.db`)
- LocalDB
- `Encrypt=False` / optional encryption

Never log connection strings.

## EF Core wiring

Provider selection is centralized in `EcosystemDbContextConfiguration`.

- SQLite → `UseSqlite` + SQLite migration assembly filter
- SQL Server → `UseSqlServer` + `EnableRetryOnFailure` + SQL Server migration assembly filter

Do not call `UseSqlite` / `UseSqlServer` from application services.

## Migrations policy

Preferred Production approach:

1. Run `dotnet ef database update` (or equivalent deploy step) against SQL Server **before** traffic.
2. Set `Ecosystem:Database:ApplyMigrationsOnStartup=false` for multi-instance hosts.

`ApplyMigrationsOnStartup=true` remains acceptable for single-instance / controlled rollouts, but is not the preferred multi-instance policy.

SQL Server migrations live under:

`Persistence/Migrations/SqlServer`

SQLite migrations remain under:

`Persistence/Migrations/Sqlite`

## DateTimeOffset / outbox

SQL Server translates `DateTimeOffset` comparisons server-side. The commercial outbox uses SQL filters on SQL Server and keeps SQLite client-side filtering only where EF translation is unreliable.

## Money

Financial amounts are stored as `long` minor units (`bigint`). Do not introduce floating-point money columns.

## Health / readiness

`/health/ready` checks:

- connectivity
- pending migrations
- outbox table access

It does **not** expose server or database names.

## Related docs

- [BACKUP-RESTORE.md](./BACKUP-RESTORE.md)
- [DISASTER-RECOVERY.md](./DISASTER-RECOVERY.md)
- [../release/HUB-V1-PRODUCTION-CHECKLIST.md](../release/HUB-V1-PRODUCTION-CHECKLIST.md)
